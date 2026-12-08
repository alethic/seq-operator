using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Options;
using Alethic.Seq.Operator.Shared;
using Alethic.Seq.Operator.Signals;

using k8s.Models;

using KubeOps.Abstractions.Rbac;
using KubeOps.Abstractions.Reconciliation.Controller;
using KubeOps.KubernetesClient;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Newtonsoft.Json;

using Seq.Api;
using Seq.Api.Client;
using Seq.Api.Model;
using Seq.Api.Model.Dashboarding;
using Seq.Api.Model.Shared;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// Reconciles <see cref="V1Dashboard"/> resources with dashboards in the Seq instance each one references: creates
    /// the dashboard, applies the configuration to it, mirrors it in the status, and deletes it from Seq when the
    /// resource is deleted.
    /// </summary>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1Dashboard), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Signal), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1DashboardController :
        V1InstanceEntityController<V1Dashboard, V1DashboardSpec, V1DashboardStatus, V1DashboardConf, V1DashboardInfo>,
        IEntityController<V1Dashboard>
    {

        /// <summary>
        /// Returns <c>null</c> for a <c>null</c> or empty string, and the string otherwise, so that an empty string and an
        /// absent value are treated alike.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        static string? EmptyToNull(string? value) => string.IsNullOrEmpty(value) ? null : value;

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="kube"></param>
        /// <param name="cache"></param>
        /// <param name="lookup"></param>
        /// <param name="options"></param>
        /// <param name="logger"></param>
        public V1DashboardController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1DashboardController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "Dashboard";

        /// <inheritdoc />
        protected override Task<bool> CanCreateFromAsync(V1Instance instance, V1Dashboard entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.Dashboards?.Create, cancellationToken);

        /// <inheritdoc />
        protected override async Task<V1DashboardInfo?> GetAsync(V1Dashboard entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await FindDashboardAsync(api, id, cancellationToken));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override Task<string?> ValidateUpdateAsync(V1Instance instance, V1Dashboard entity, V1DashboardConf? conf, CancellationToken cancellationToken)
        {
            return Task.FromResult(conf?.Validate());
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateCreateAsync(V1Instance instance, V1Dashboard entity, V1DashboardConf? conf, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(conf?.Title))
                return "title is required to create a dashboard";

            return await base.ValidateCreateAsync(instance, entity, conf, cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1Dashboard entity, SeqConnection api, V1DashboardConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            // start from the server's defaults, so that whatever the spec leaves out is what Seq would choose
            var data = await api.Dashboards.TemplateAsync(cancellationToken: cancellationToken);

            // shared rather than personal to whichever user the operator is signed in as
            data.OwnerId = null;

            if (conf is not null)
                ApplyToApi(data, conf, await ResolveSignalsAsync(instance, entity, conf, cancellationToken));

            Logger.LogInformation("{EntityTypeName} creating Dashboard in Seq.", EntityTypeName);
            var self = await api.Dashboards.AddAsync(data, cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully created Dashboard in Seq with id: {Id}", EntityTypeName, self.Id);

            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1Dashboard entity, SeqConnection api, string id, V1DashboardInfo? info, V1DashboardConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null)
                return;

            var signalIdOf = await ResolveSignalsAsync(instance, entity, conf, cancellationToken);
            var data = await FindDashboardAsync(api, id, cancellationToken);
            if (ApplyToApi(data, conf, signalIdOf))
            {
                Logger.LogInformation("{EntityTypeName} updating Dashboard in Seq with id: {Id}", EntityTypeName, id);
                await api.Dashboards.UpdateAsync(data, cancellationToken);
                Logger.LogInformation("{EntityTypeName} successfully updated Dashboard in Seq with id: {Id}", EntityTypeName, id);

                // a Seq that drops a field the spec sets, as one without a query's dataSource and joins does, would
                // otherwise be rewritten on every reconcile without anything saying why
                if (ApplyToApi(await FindDashboardAsync(api, id, cancellationToken), conf, signalIdOf))
                    throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} could not be applied: Seq did not keep every field the spec sets. A query's dataSource and joins need a Seq version that supports them.");
            }
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} deleting Dashboard from Seq with ID: {Id} (reason: Kubernetes entity deleted)", EntityTypeName, id);
            await api.Dashboards.RemoveAsync(await FindDashboardAsync(api, id, cancellationToken), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully deleted Dashboard from Seq with ID: {Id}", EntityTypeName, id);
        }

        /// <summary>
        /// Reads the dashboard with the given ID from Seq. Seq.Api's own <c>FindAsync</c> always asks for the full
        /// dashboard with a <c>partial</c> parameter, which Seq 2025.2 and earlier do not accept, so the dashboard is
        /// read through the item link with its ID alone, which every version accepts.
        /// </summary>
        /// <param name="api"></param>
        /// <param name="id"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        static async Task<DashboardEntity> FindDashboardAsync(SeqConnection api, string id, CancellationToken cancellationToken)
        {
            var root = await api.Client.GetRootAsync(cancellationToken);
            var group = await api.Client.GetAsync<ResourceGroup>(root, "DashboardsResources", cancellationToken: cancellationToken);
            return await api.Client.GetAsync<DashboardEntity>(group, "Item", new Dictionary<string, object>() { ["id"] = id }, cancellationToken);
        }

        /// <summary>
        /// Resolves the Signal resources <paramref name="conf"/> references by name, in any of its signal expressions,
        /// and returns what gives the Seq ID of each.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="conf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<Func<V1EntityReference, string>> ResolveSignalsAsync(V1Instance instance, V1Dashboard entity, V1DashboardConf conf, CancellationToken cancellationToken)
        {
            var ns = entity.Namespace();
            var ids = new Dictionary<(string Namespace, string Name), string>();

            foreach (var reference in conf.SignalReferences())
            {
                var key = (reference.Namespace ?? ns, reference.Name ?? "");
                if (ids.ContainsKey(key) == false)
                    ids[key] = await ResolveReferenceIdAsync<V1Signal>(instance, entity, "Signal", reference, i => i.Spec.InstanceRef, i => i.Status?.Id, cancellationToken);
            }

            return reference => ids[(reference.Namespace ?? ns, reference.Name ?? "")];
        }

        /// <summary>
        /// Translates a <see cref="DashboardEntity"/> to a <see cref="V1DashboardInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static V1DashboardInfo ToInfo(DashboardEntity source) => new V1DashboardInfo()
        {
            Title = source.Title,
            OwnerId = source.OwnerId,
            Protected = source.IsProtected,
            SignalExpression = SignalExpressions.ToInfo(source.SignalExpression),
            Charts = (source.Charts ?? []).Select(ToInfo).ToList(),
        };

        /// <summary>
        /// Translates a <see cref="ChartPart"/> to a <see cref="V1DashboardChartInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static V1DashboardChartInfo ToInfo(ChartPart source) => new V1DashboardChartInfo()
        {
            Id = source.Id,
            Title = source.Title,
            Description = source.Description,
            SignalExpression = SignalExpressions.ToInfo(source.SignalExpression),
            Queries = (source.Queries ?? []).Select(ToInfo).ToList(),
            DisplayStyle = source.DisplayStyle is { } style ? new V1DashboardChartDisplayStyle() { WidthColumns = style.WidthColumns, HeightRows = style.HeightRows } : null,
        };

        /// <summary>
        /// Translates a <see cref="ChartQueryPart"/> to a <see cref="V1DashboardChartQueryInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static V1DashboardChartQueryInfo ToInfo(ChartQueryPart source) => new V1DashboardChartQueryInfo()
        {
            Id = source.Id,
            DataSource = SeqApiMapping.ToInfo(source.DataSource),
            Joins = (source.Joins ?? []).Select(V1Join.ToInfo).ToList(),
            Measurements = (source.Measurements ?? []).Select(i => new V1DashboardChartMeasurement() { Label = i.Label, Value = i.Value }).ToList(),
            Where = source.Where,
            SignalExpression = SignalExpressions.ToInfo(source.SignalExpression),
            GroupBy = (source.GroupBy ?? []).ToList(),
            DisplayStyle = source.DisplayStyle is { } style ? ToInfo(style) : null,
            Having = source.Having,
            OrderBy = (source.OrderBy ?? []).ToList(),
            Limit = source.Limit,
        };

        /// <summary>
        /// Translates a <see cref="MeasurementDisplayStylePart"/> to a <see cref="V1DashboardMeasurementDisplayStyle"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static V1DashboardMeasurementDisplayStyle ToInfo(MeasurementDisplayStylePart source) => new V1DashboardMeasurementDisplayStyle()
        {
            Type = ToInfo(source.Type),
            LineFillToZeroY = source.LineFillToZeroY,
            LineShowMarkers = source.LineShowMarkers,
            BarOverlaySum = source.BarOverlaySum,
            UseLogarithmicScale = source.UseLogarithmicScale,
            SuppressLegend = source.SuppressLegend,
            Palette = ToInfo(source.Palette),
        };

        /// <summary>
        /// Translates a <see cref="MeasurementDisplayType"/> to a <see cref="V1DashboardMeasurementDisplayType"/>.
        /// </summary>
        /// <param name="type"></param>
        /// <returns></returns>
        internal static V1DashboardMeasurementDisplayType ToInfo(MeasurementDisplayType type) => type switch
        {
            MeasurementDisplayType.Line => V1DashboardMeasurementDisplayType.Line,
            MeasurementDisplayType.Bar => V1DashboardMeasurementDisplayType.Bar,
            MeasurementDisplayType.Point => V1DashboardMeasurementDisplayType.Point,
            MeasurementDisplayType.Value => V1DashboardMeasurementDisplayType.Value,
            MeasurementDisplayType.Pie => V1DashboardMeasurementDisplayType.Pie,
            MeasurementDisplayType.Table => V1DashboardMeasurementDisplayType.Table,
            MeasurementDisplayType.Heatmap => V1DashboardMeasurementDisplayType.Heatmap,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

        /// <summary>
        /// Translates a <see cref="V1DashboardMeasurementDisplayType"/> to a <see cref="MeasurementDisplayType"/>.
        /// </summary>
        /// <param name="type"></param>
        /// <returns></returns>
        internal static MeasurementDisplayType ToApi(V1DashboardMeasurementDisplayType type) => type switch
        {
            V1DashboardMeasurementDisplayType.Line => MeasurementDisplayType.Line,
            V1DashboardMeasurementDisplayType.Bar => MeasurementDisplayType.Bar,
            V1DashboardMeasurementDisplayType.Point => MeasurementDisplayType.Point,
            V1DashboardMeasurementDisplayType.Value => MeasurementDisplayType.Value,
            V1DashboardMeasurementDisplayType.Pie => MeasurementDisplayType.Pie,
            V1DashboardMeasurementDisplayType.Table => MeasurementDisplayType.Table,
            V1DashboardMeasurementDisplayType.Heatmap => MeasurementDisplayType.Heatmap,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

        /// <summary>
        /// Translates a <see cref="MeasurementDisplayPalette"/> to a <see cref="V1DashboardMeasurementDisplayPalette"/>.
        /// </summary>
        /// <param name="palette"></param>
        /// <returns></returns>
        internal static V1DashboardMeasurementDisplayPalette ToInfo(MeasurementDisplayPalette palette) => palette switch
        {
            MeasurementDisplayPalette.Default => V1DashboardMeasurementDisplayPalette.Default,
            MeasurementDisplayPalette.Reds => V1DashboardMeasurementDisplayPalette.Reds,
            MeasurementDisplayPalette.Greens => V1DashboardMeasurementDisplayPalette.Greens,
            MeasurementDisplayPalette.Blues => V1DashboardMeasurementDisplayPalette.Blues,
            MeasurementDisplayPalette.OrangePurple => V1DashboardMeasurementDisplayPalette.OrangePurple,
            _ => throw new ArgumentOutOfRangeException(nameof(palette), palette, null),
        };

        /// <summary>
        /// Translates a <see cref="V1DashboardMeasurementDisplayPalette"/> to a <see cref="MeasurementDisplayPalette"/>.
        /// </summary>
        /// <param name="palette"></param>
        /// <returns></returns>
        internal static MeasurementDisplayPalette ToApi(V1DashboardMeasurementDisplayPalette palette) => palette switch
        {
            V1DashboardMeasurementDisplayPalette.Default => MeasurementDisplayPalette.Default,
            V1DashboardMeasurementDisplayPalette.Reds => MeasurementDisplayPalette.Reds,
            V1DashboardMeasurementDisplayPalette.Greens => MeasurementDisplayPalette.Greens,
            V1DashboardMeasurementDisplayPalette.Blues => MeasurementDisplayPalette.Blues,
            V1DashboardMeasurementDisplayPalette.OrangePurple => MeasurementDisplayPalette.OrangePurple,
            _ => throw new ArgumentOutOfRangeException(nameof(palette), palette, null),
        };

        /// <summary>
        /// Applies <paramref name="conf"/> to <paramref name="target"/>, and returns whether anything changed. Fields the
        /// configuration leaves out are left as they are.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <param name="signalIdOf">Gives the Seq ID of a Signal resource the configuration references by name.</param>
        /// <returns></returns>
        internal static bool ApplyToApi(DashboardEntity target, V1DashboardConf conf, Func<V1EntityReference, string> signalIdOf)
        {
            var changed = false;

            if (conf.Title is not null && target.Title != conf.Title)
            {
                target.Title = conf.Title;
                changed = true;
            }

            if (conf.Protected is bool isProtected && target.IsProtected != isProtected)
            {
                target.IsProtected = isProtected;
                changed = true;
            }

            if (conf.SignalExpression is { } expression)
            {
                var signal = expression.ToApi(signalIdOf);
                if (SignalExpressions.ToInfo(target.SignalExpression) != SignalExpressions.ToInfo(signal))
                {
                    target.SignalExpression = signal;
                    changed = true;
                }
            }

            if (conf.Charts is { } charts)
            {
                target.Charts ??= [];

                var existing = MatchCharts(target.Charts, charts.Select(i => i.Title ?? "").ToList());
                var desired = charts.Select((chart, i) => ToApi(chart, existing[i], signalIdOf)).ToList();
                if (desired.Count != target.Charts.Count || desired.Zip(target.Charts).Any(i => AreEqual(i.First, i.Second) == false))
                {
                    target.Charts = desired;
                    changed = true;
                }
            }

            return changed;
        }

        /// <summary>
        /// Returns, for each desired chart title, the chart Seq has that a desired chart with that title takes the place
        /// of, or <c>null</c> if there is none: the chart in the same position if it has the same title, or else the
        /// first chart with that title no other desired chart has taken.
        /// </summary>
        /// <param name="target">The charts Seq has.</param>
        /// <param name="titles">The title of each desired chart, in order.</param>
        /// <returns></returns>
        internal static ChartPart?[] MatchCharts(IReadOnlyList<ChartPart> target, IReadOnlyList<string> titles)
        {
            var result = new ChartPart?[titles.Count];
            var taken = new bool[target.Count];

            for (var i = 0; i < titles.Count && i < target.Count; i++)
            {
                if (target[i].Title == titles[i])
                {
                    result[i] = target[i];
                    taken[i] = true;
                }
            }

            for (var i = 0; i < titles.Count; i++)
            {
                if (result[i] is not null)
                    continue;

                for (var j = 0; j < target.Count; j++)
                {
                    if (taken[j] == false && target[j].Title == titles[i])
                    {
                        result[i] = target[j];
                        taken[j] = true;
                        break;
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Returns a deep copy of a part of a dashboard, with every field Seq's API model holds, including those the
        /// spec has no place for, so that rewriting the dashboard keeps them.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static T Copy<T>(T source) where T : class
        {
            // explicit settings, so that defaults set globally for some other purpose cannot change what is copied
            var settings = new JsonSerializerSettings();
            return JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(source, settings), settings) ?? throw new InvalidOperationException($"Could not copy a {typeof(T).Name}.");
        }

        /// <summary>
        /// Builds the chart Seq should have for <paramref name="source"/>, taking the place of <paramref name="existing"/>:
        /// it starts as a copy of that chart, so it keeps its ID and whatever the source leaves out, and only the fields
        /// the source sets are changed. A new chart starts from Seq's defaults.
        /// </summary>
        /// <param name="source"></param>
        /// <param name="existing">The chart Seq has that this one takes the place of, if any.</param>
        /// <param name="signalIdOf"></param>
        /// <returns></returns>
        static ChartPart ToApi(V1DashboardChart source, ChartPart? existing, Func<V1EntityReference, string> signalIdOf)
        {
            var chart = existing is null ? new ChartPart() : Copy(existing);
            var existingQueries = existing?.Queries ?? [];

            chart.Title = source.Title;

            if (source.Description is { } description)
                chart.Description = EmptyToNull(description);

            if (source.SignalExpression is { } expression)
                chart.SignalExpression = expression.ToApi(signalIdOf);

            if (source.Queries is { } queries)
                chart.Queries = queries.Select((query, i) => ToApi(query, i < existingQueries.Count ? existingQueries[i] : null, signalIdOf)).ToList();

            chart.Queries ??= [];
            chart.DisplayStyle ??= new ChartDisplayStylePart();

            if (source.DisplayStyle?.WidthColumns is int widthColumns)
                chart.DisplayStyle.WidthColumns = widthColumns;

            if (source.DisplayStyle?.HeightRows is int heightRows)
                chart.DisplayStyle.HeightRows = heightRows;

            return chart;
        }

        /// <summary>
        /// Builds the query Seq should have for <paramref name="source"/>, taking the place of <paramref name="existing"/>:
        /// it starts as a copy of that query, so it keeps its ID and whatever the source leaves out, and only the fields
        /// the source sets are changed. A new query starts from Seq's defaults.
        /// </summary>
        /// <param name="source"></param>
        /// <param name="existing">The query Seq has that this one takes the place of, if any.</param>
        /// <param name="signalIdOf"></param>
        /// <returns></returns>
        static ChartQueryPart ToApi(V1DashboardChartQuery source, ChartQueryPart? existing, Func<V1EntityReference, string> signalIdOf)
        {
            var query = existing is null ? new ChartQueryPart() : Copy(existing);

            if (source.DataSource is { } dataSource)
                query.DataSource = SeqApiMapping.ToApi(dataSource);

            if (source.Joins is { } joins)
                query.Joins = joins.Select(i => i.ToApi()).ToList();

            // Seq trims the query's expressions when it stores them, so they are trimmed here too: otherwise a value
            // with surrounding whitespace, such as a YAML block scalar's trailing newline, would never compare equal
            if (source.Measurements is { } measurements)
                query.Measurements = measurements.Select(i => new ColumnPart() { Value = i.Value?.Trim(), Label = i.Label?.Trim() }).ToList();

            if (source.Where is { } where)
                query.Where = EmptyToNull(where.Trim());

            if (source.SignalExpression is { } expression)
                query.SignalExpression = expression.ToApi(signalIdOf);

            if (source.GroupBy is { } groupBy)
                query.GroupBy = groupBy.Select(i => i.Trim()).ToList();

            if (source.Having is { } having)
                query.Having = EmptyToNull(having.Trim());

            if (source.OrderBy is { } orderBy)
                query.OrderBy = orderBy.Select(i => i.Trim()).ToList();

            if (source.Limit is int limit)
                query.Limit = limit == 0 ? null : limit;

            query.DisplayStyle ??= new MeasurementDisplayStylePart();

            if (source.DisplayStyle is { } style)
            {
                if (style.Type is { } type)
                    query.DisplayStyle.Type = ToApi(type);

                if (style.LineFillToZeroY is bool lineFillToZeroY)
                    query.DisplayStyle.LineFillToZeroY = lineFillToZeroY;

                if (style.LineShowMarkers is bool lineShowMarkers)
                    query.DisplayStyle.LineShowMarkers = lineShowMarkers;

                if (style.BarOverlaySum is bool barOverlaySum)
                    query.DisplayStyle.BarOverlaySum = barOverlaySum;

                if (style.UseLogarithmicScale is bool useLogarithmicScale)
                    query.DisplayStyle.UseLogarithmicScale = useLogarithmicScale;

                if (style.SuppressLegend is bool suppressLegend)
                    query.DisplayStyle.SuppressLegend = suppressLegend;

                if (style.Palette is { } palette)
                    query.DisplayStyle.Palette = ToApi(palette);
            }

            return query;
        }

        /// <summary>
        /// Returns whether the chart Seq has is the desired one.
        /// </summary>
        /// <param name="desired"></param>
        /// <param name="actual"></param>
        /// <returns></returns>
        static bool AreEqual(ChartPart desired, ChartPart actual)
        {
            var desiredQueries = desired.Queries ?? [];
            var actualQueries = actual.Queries ?? [];

            return desired.Id == actual.Id
                && desired.Title == actual.Title
                && EmptyToNull(desired.Description) == EmptyToNull(actual.Description)
                && SignalExpressions.ToInfo(desired.SignalExpression) == SignalExpressions.ToInfo(actual.SignalExpression)
                && desired.DisplayStyle?.WidthColumns == actual.DisplayStyle?.WidthColumns
                && desired.DisplayStyle?.HeightRows == actual.DisplayStyle?.HeightRows
                && desiredQueries.Count == actualQueries.Count
                && desiredQueries.Zip(actualQueries).All(i => AreEqual(i.First, i.Second));
        }

        /// <summary>
        /// Returns whether the query Seq has is the desired one.
        /// </summary>
        /// <param name="desired"></param>
        /// <param name="actual"></param>
        /// <returns></returns>
        static bool AreEqual(ChartQueryPart desired, ChartQueryPart actual)
        {
            var desiredMeasurements = desired.Measurements ?? [];
            var actualMeasurements = actual.Measurements ?? [];

            return desired.Id == actual.Id
                && desired.DataSource == actual.DataSource
                && V1Join.AreEqual(desired.Joins, actual.Joins)
                && desiredMeasurements.Count == actualMeasurements.Count
                && desiredMeasurements.Zip(actualMeasurements).All(i => i.First.Value == i.Second.Value && i.First.Label == i.Second.Label)
                && EmptyToNull(desired.Where) == EmptyToNull(actual.Where)
                && SignalExpressions.ToInfo(desired.SignalExpression) == SignalExpressions.ToInfo(actual.SignalExpression)
                && (desired.GroupBy ?? []).SequenceEqual(actual.GroupBy ?? [])
                && AreEqual(desired.DisplayStyle, actual.DisplayStyle)
                && EmptyToNull(desired.Having) == EmptyToNull(actual.Having)
                && (desired.OrderBy ?? []).SequenceEqual(actual.OrderBy ?? [])
                && desired.Limit == actual.Limit;
        }

        /// <summary>
        /// Returns whether a query's display style in Seq is the desired one.
        /// </summary>
        /// <param name="desired"></param>
        /// <param name="actual"></param>
        /// <returns></returns>
        static bool AreEqual(MeasurementDisplayStylePart? desired, MeasurementDisplayStylePart? actual)
        {
            if (desired is null || actual is null)
                return desired is null && actual is null;

            return desired.Type == actual.Type
                && desired.LineFillToZeroY == actual.LineFillToZeroY
                && desired.LineShowMarkers == actual.LineShowMarkers
                && desired.BarOverlaySum == actual.BarOverlaySum
                && desired.UseLogarithmicScale == actual.UseLogarithmicScale
                && desired.SuppressLegend == actual.SuppressLegend
                && desired.Palette == actual.Palette;
        }

    }

}
