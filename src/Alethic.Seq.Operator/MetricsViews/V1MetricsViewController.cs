using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Options;
using Alethic.Seq.Operator.Shared;

using k8s.Models;

using KubeOps.Abstractions.Rbac;
using KubeOps.Abstractions.Reconciliation.Controller;
using KubeOps.KubernetesClient;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Seq.Api;
using Seq.Api.Client;
using Seq.Api.Model.Metrics;

namespace Alethic.Seq.Operator.MetricsViews
{

    /// <summary>
    /// Reconciles <see cref="V1MetricsView"/> resources with views in the Metrics screen of the Seq instance each one
    /// references: creates the view, shared rather than owned by the user the operator signs in as, applies the
    /// configuration to it, mirrors it in the status, and deletes it from Seq when the resource is deleted.
    /// </summary>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1MetricsView), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1MetricsViewController :
        V1InstanceEntityController<V1MetricsView, V1MetricsViewSpec, V1MetricsViewStatus, V1MetricsViewConf, V1MetricsViewInfo>,
        IEntityController<V1MetricsView>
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
        public V1MetricsViewController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1MetricsViewController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "MetricsView";

        /// <inheritdoc />
        protected override Task<bool> CanCreateFromAsync(V1Instance instance, V1MetricsView entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.MetricsViews?.Create, cancellationToken);

        /// <inheritdoc />
        protected override async Task<V1MetricsViewInfo?> GetAsync(V1MetricsView entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.Views.FindAsync(id, cancellationToken: cancellationToken));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override Task<string?> ValidateUpdateAsync(V1Instance instance, V1MetricsView entity, V1MetricsViewConf? conf, CancellationToken cancellationToken)
        {
            return Task.FromResult(conf?.Validate());
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateCreateAsync(V1Instance instance, V1MetricsView entity, V1MetricsViewConf? conf, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(conf?.Title))
                return "title is required to create a metrics view";

            return await base.ValidateCreateAsync(instance, entity, conf, cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1MetricsView entity, SeqConnection api, V1MetricsViewConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            // start from the server's defaults, so that whatever the spec leaves out is what Seq would choose
            var data = await api.Views.TemplateAsync(cancellationToken);

            // shared rather than personal to whichever user the operator is signed in as
            data.OwnerId = null;

            if (conf is not null)
                ApplyToApi(data, conf);

            Logger.LogInformation("{EntityTypeName} creating metrics view in Seq.", EntityTypeName);
            var self = await api.Views.AddAsync(data, cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully created metrics view in Seq with id: {Id}", EntityTypeName, self.Id);

            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1MetricsView entity, SeqConnection api, string id, V1MetricsViewInfo? info, V1MetricsViewConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null)
                return;

            var data = await api.Views.FindAsync(id, cancellationToken: cancellationToken);
            if (ApplyToApi(data, conf))
            {
                Logger.LogInformation("{EntityTypeName} updating metrics view in Seq with id: {Id}", EntityTypeName, id);
                await api.Views.UpdateAsync(data, cancellationToken);
                Logger.LogInformation("{EntityTypeName} successfully updated metrics view in Seq with id: {Id}", EntityTypeName, id);
            }
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} deleting metrics view from Seq with ID: {Id} (reason: Kubernetes entity deleted)", EntityTypeName, id);
            await api.Views.RemoveAsync(await api.Views.FindAsync(id, cancellationToken: cancellationToken), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully deleted metrics view from Seq with ID: {Id}", EntityTypeName, id);
        }

        /// <summary>
        /// Translates a <see cref="ViewEntity"/> to a <see cref="V1MetricsViewInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static V1MetricsViewInfo ToInfo(ViewEntity source) => new V1MetricsViewInfo()
        {
            Title = source.Title,
            Description = source.Description,
            OwnerId = source.OwnerId,
            Protected = source.IsProtected,
            GroupKeyExpressions = source.GroupKeyExpressions?.ToList() ?? [],
            Filters = (source.Filters ?? []).Select(V1DescriptiveFilter.FromApi).ToList(),
            DimensionFilters = (source.DimensionFilters ?? []).Select(ToInfo).ToList(),
            PinnedMetrics = (source.PinnedMetrics ?? []).Select(ToInfo).ToList(),
        };

        /// <summary>
        /// Translates a <see cref="DimensionFilterPart"/> to a <see cref="V1MetricsDimensionFilter"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static V1MetricsDimensionFilter ToInfo(DimensionFilterPart source) => new V1MetricsDimensionFilter()
        {
            Accessor = source.Accessor,
            Operator = ToInfo(source.Operator),
            Value = ToInfo(source.Value),
        };

        /// <summary>
        /// Translates a <see cref="StandaloneMetricPart"/> to a <see cref="V1MetricsViewPinnedMetric"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static V1MetricsViewPinnedMetric ToInfo(StandaloneMetricPart source) => new V1MetricsViewPinnedMetric()
        {
            Metric = source.Metric is { } metric ? new V1MetricsViewMetric()
            {
                Accessor = metric.Accessor,
                Name = metric.Name,
                Kind = metric.Kind,
                Unit = metric.Unit,
                Description = metric.Description,
            } : null,
            GroupKeyExpressions = source.GroupKeyExpressions?.ToList() ?? [],
            NonGroupingCondition = source.NonGroupingCondition,
            UseLogarithmicScale = source.UseLogarithmicScale,
            ShowZero = source.ShowZero,
            AggregationPreference = source.AggregationPreference is { } preference ? ToInfo(preference) : null,
            DisplayExpressionFilters = (source.DisplayExpressionFilters ?? []).Select(V1DescriptiveFilter.FromApi).ToList(),
            DisplayGroupKeyExpressions = source.DisplayGroupKeyExpressions?.ToList() ?? [],
            DisplayDimensionFilters = (source.DisplayDimensionFilters ?? []).Select(ToInfo).ToList(),
        };

        /// <summary>
        /// Applies <paramref name="conf"/> to <paramref name="target"/>, and returns whether anything changed. Fields the
        /// configuration leaves out are left as they are; a list that is set replaces the one Seq has.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <returns></returns>
        internal static bool ApplyToApi(ViewEntity target, V1MetricsViewConf conf)
        {
            var changed = false;

            if (conf.Title is not null && target.Title != conf.Title)
            {
                target.Title = conf.Title;
                changed = true;
            }

            if (conf.Description is not null && EmptyToNull(target.Description) != EmptyToNull(conf.Description))
            {
                target.Description = EmptyToNull(conf.Description);
                changed = true;
            }

            if (conf.Protected is bool isProtected && target.IsProtected != isProtected)
            {
                target.IsProtected = isProtected;
                changed = true;
            }

            if (conf.GroupKeyExpressions is { } groupKeyExpressions && (target.GroupKeyExpressions ?? []).SequenceEqual(groupKeyExpressions) == false)
            {
                target.GroupKeyExpressions = groupKeyExpressions.ToList();
                changed = true;
            }

            if (conf.Filters is { } filters)
            {
                var desired = DescriptiveFilters.ToApi(target.Filters ?? [], filters);
                if (DescriptiveFilters.AreEqual(desired, target.Filters) == false)
                {
                    target.Filters = desired;
                    changed = true;
                }
            }

            if (conf.DimensionFilters is { } dimensionFilters)
            {
                var desired = dimensionFilters.Select(ToApi).ToList();
                if (AreEqual(desired, target.DimensionFilters) == false)
                {
                    target.DimensionFilters = desired;
                    changed = true;
                }
            }

            if (conf.PinnedMetrics is { } pinnedMetrics)
            {
                var desired = ToApi(target.PinnedMetrics ?? [], pinnedMetrics);
                if (AreEqual(desired, target.PinnedMetrics) == false)
                {
                    target.PinnedMetrics = desired;
                    changed = true;
                }
            }

            return changed;
        }

        /// <summary>
        /// Builds the pinned metrics <paramref name="source"/> asks for. Each takes the place of the one Seq has of the
        /// same metric: the one in the same position if it is, or else the first such one not already taken. The fields
        /// the source leaves out keep that one's values, and so does the condition Seq derives for the metric, as long
        /// as its kind and unit are the same; Seq derives it again for any other.
        /// </summary>
        /// <param name="target">The pinned metrics Seq has.</param>
        /// <param name="source">The pinned metrics the configuration gives, each with a metric accessor.</param>
        /// <returns></returns>
        static List<StandaloneMetricPart> ToApi(IReadOnlyList<StandaloneMetricPart> target, IList<V1MetricsViewPinnedMetric> source)
        {
            var taken = new bool[target.Count];
            var matched = new StandaloneMetricPart?[source.Count];
            static bool IsSameMetric(StandaloneMetricPart t, V1MetricsViewPinnedMetric s) => t.Metric?.Accessor == s.Metric?.Accessor;

            for (var i = 0; i < source.Count && i < target.Count; i++)
            {
                if (IsSameMetric(target[i], source[i]))
                {
                    matched[i] = target[i];
                    taken[i] = true;
                }
            }

            for (var i = 0; i < source.Count; i++)
            {
                if (matched[i] is not null)
                    continue;

                for (var j = 0; j < target.Count; j++)
                {
                    if (taken[j] == false && IsSameMetric(target[j], source[i]))
                    {
                        matched[i] = target[j];
                        taken[j] = true;
                        break;
                    }
                }
            }

            return source.Select((src, i) => ToApi(src, matched[i])).ToList();
        }

        /// <summary>
        /// Builds the pinned metric <paramref name="source"/> asks for, taking what it leaves out from
        /// <paramref name="existing"/>, the one Seq has of the same metric, if any.
        /// </summary>
        /// <param name="source"></param>
        /// <param name="existing"></param>
        /// <returns></returns>
        static StandaloneMetricPart ToApi(V1MetricsViewPinnedMetric source, StandaloneMetricPart? existing)
        {
            var metric = source.Metric!;
            var kind = ToApiKind(metric.Kind) ?? existing?.Metric?.Kind;
            var unit = metric.Unit ?? existing?.Metric?.Unit;
            var groupKeyExpressions = source.GroupKeyExpressions?.ToList() ?? existing?.GroupKeyExpressions ?? [];
            var nonGroupingCondition = source.NonGroupingCondition ?? existing?.NonGroupingCondition;

            // the condition Seq works out for a pinned metric, and the group key it is indexed by, follow from its kind,
            // unit, group key expressions and non-grouping condition: when any of them changes, they are left out for
            // Seq to work out again
            var sameDefinition = existing?.Metric is { } e
                && e.Kind == kind
                && e.Unit == unit
                && (existing.GroupKeyExpressions ?? []).SequenceEqual(groupKeyExpressions)
                && existing.NonGroupingCondition == nonGroupingCondition;

            return new StandaloneMetricPart()
            {
                Metric = new MetricPart()
                {
                    Accessor = metric.Accessor!,
                    Name = metric.Name ?? existing?.Metric?.Name ?? metric.Accessor!,
                    Kind = kind!,
                    Unit = unit,
                    Description = metric.Description ?? existing?.Metric?.Description,
                    GroupKey = sameDefinition ? existing!.Metric.GroupKey : [],
                    Condition = sameDefinition ? existing!.Metric.Condition : null,
                },
                GroupKeyExpressions = groupKeyExpressions,
                NonGroupingCondition = nonGroupingCondition,
                UseLogarithmicScale = source.UseLogarithmicScale ?? existing?.UseLogarithmicScale ?? false,
                ShowZero = source.ShowZero ?? existing?.ShowZero ?? false,
                AggregationPreference = source.AggregationPreference is { } preference ? ToApi(preference) : existing?.AggregationPreference,
                DisplayExpressionFilters = source.DisplayExpressionFilters is { } filters ? DescriptiveFilters.ToApi(existing?.DisplayExpressionFilters ?? [], filters) : existing?.DisplayExpressionFilters ?? [],
                DisplayGroupKeyExpressions = source.DisplayGroupKeyExpressions?.ToList() ?? existing?.DisplayGroupKeyExpressions ?? [],
                DisplayDimensionFilters = source.DisplayDimensionFilters?.Select(ToApi).ToList() ?? existing?.DisplayDimensionFilters ?? [],
            };
        }

        /// <summary>
        /// Writes the kind of a metric as Seq does: <c>Sum</c>, <c>Gauge</c> or <c>Histogram</c>, in any case, take
        /// Seq's case, and any other kind is left as it is.
        /// </summary>
        /// <param name="kind"></param>
        /// <returns></returns>
        internal static string? ToApiKind(string? kind)
        {
            foreach (var known in (string[])["Sum", "Gauge", "Histogram"])
                if (string.Equals(kind, known, StringComparison.OrdinalIgnoreCase))
                    return known;

            return kind;
        }

        /// <summary>
        /// Builds the dimension filter <paramref name="source"/> asks for.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static DimensionFilterPart ToApi(V1MetricsDimensionFilter source) => new DimensionFilterPart()
        {
            Accessor = source.Accessor!,
            Operator = ToApi(source.Operator ?? V1MetricsDimensionFilterOperator.Include),
            Value = source.Operator == V1MetricsDimensionFilterOperator.Has ? null : ToApi(source.Value),
        };

        /// <summary>
        /// Translates the value of a dimension filter, as Seq returns it, to an integer or a string. A value of any other
        /// kind shows as its JSON.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        internal static IntOrString? ToInfo(object? value) => value switch
        {
            null => null,
            string s => s,
            long l => V1MetricsDimensionValue.Integer(l),
            int i => V1MetricsDimensionValue.Integer(i),
            _ => EventPropertyValues.FromApi(value)?.ToJsonString(),
        };

        /// <summary>
        /// Translates the value of a dimension filter to one Seq's API writes as it was written: an integer stays an
        /// integer, and a string stays a string, digits and all.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        internal static object? ToApi(IntOrString? value)
        {
            if (value?.Value is not { } text)
                return null;

            return V1MetricsDimensionValue.IsInteger(value) ? long.Parse(text, CultureInfo.InvariantCulture) : text;
        }

        /// <summary>
        /// Returns whether two lists of dimension filters are the same, in the same order.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        static bool AreEqual(IReadOnlyList<DimensionFilterPart>? a, IReadOnlyList<DimensionFilterPart>? b)
        {
            a ??= [];
            b ??= [];
            return a.Count == b.Count && a.Zip(b).All(i => i.First.Accessor == i.Second.Accessor && i.First.Operator == i.Second.Operator && JsonNode.DeepEquals(EventPropertyValues.FromApi(i.First.Value), EventPropertyValues.FromApi(i.Second.Value)));
        }

        /// <summary>
        /// Returns whether two lists of pinned metrics are the same, in the same order.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        static bool AreEqual(IReadOnlyList<StandaloneMetricPart>? a, IReadOnlyList<StandaloneMetricPart>? b)
        {
            a ??= [];
            b ??= [];
            return a.Count == b.Count && a.Zip(b).All(i => AreEqual(i.First, i.Second));
        }

        /// <summary>
        /// Returns whether two pinned metrics are the same.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        static bool AreEqual(StandaloneMetricPart a, StandaloneMetricPart b)
        {
            // Seq leaves out a name that is the accessor
            return a.Metric?.Accessor == b.Metric?.Accessor
                && (a.Metric?.Name ?? a.Metric?.Accessor) == (b.Metric?.Name ?? b.Metric?.Accessor)
                && a.Metric?.Kind == b.Metric?.Kind
                && a.Metric?.Unit == b.Metric?.Unit
                && a.Metric?.Description == b.Metric?.Description
                && a.Metric?.Condition == b.Metric?.Condition
                && (a.GroupKeyExpressions ?? []).SequenceEqual(b.GroupKeyExpressions ?? [])
                && a.NonGroupingCondition == b.NonGroupingCondition
                && a.UseLogarithmicScale == b.UseLogarithmicScale
                && a.ShowZero == b.ShowZero
                && a.AggregationPreference == b.AggregationPreference
                && DescriptiveFilters.AreEqual(a.DisplayExpressionFilters, b.DisplayExpressionFilters)
                && (a.DisplayGroupKeyExpressions ?? []).SequenceEqual(b.DisplayGroupKeyExpressions ?? [])
                && AreEqual(a.DisplayDimensionFilters, b.DisplayDimensionFilters);
        }

        /// <summary>
        /// Translates a <see cref="DimensionFilterOperator"/> to a <see cref="V1MetricsDimensionFilterOperator"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static V1MetricsDimensionFilterOperator ToInfo(DimensionFilterOperator source) => source switch
        {
            DimensionFilterOperator.Include => V1MetricsDimensionFilterOperator.Include,
            DimensionFilterOperator.Exclude => V1MetricsDimensionFilterOperator.Exclude,
            DimensionFilterOperator.Has => V1MetricsDimensionFilterOperator.Has,
            _ => throw new NotImplementedException(),
        };

        /// <summary>
        /// Translates a <see cref="V1MetricsDimensionFilterOperator"/> to a <see cref="DimensionFilterOperator"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static DimensionFilterOperator ToApi(V1MetricsDimensionFilterOperator source) => source switch
        {
            V1MetricsDimensionFilterOperator.Include => DimensionFilterOperator.Include,
            V1MetricsDimensionFilterOperator.Exclude => DimensionFilterOperator.Exclude,
            V1MetricsDimensionFilterOperator.Has => DimensionFilterOperator.Has,
            _ => throw new NotImplementedException(),
        };

        /// <summary>
        /// Translates a <see cref="MetricAggregationPreference"/> to a <see cref="V1MetricAggregationPreference"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static V1MetricAggregationPreference ToInfo(MetricAggregationPreference source) => source switch
        {
            MetricAggregationPreference.Total => V1MetricAggregationPreference.Total,
            MetricAggregationPreference.Sum => V1MetricAggregationPreference.Sum,
            MetricAggregationPreference.BucketSum => V1MetricAggregationPreference.BucketSum,
            MetricAggregationPreference.Min => V1MetricAggregationPreference.Min,
            MetricAggregationPreference.Mean => V1MetricAggregationPreference.Mean,
            MetricAggregationPreference.Max => V1MetricAggregationPreference.Max,
            MetricAggregationPreference.Percentiles => V1MetricAggregationPreference.Percentiles,
            _ => throw new NotImplementedException(),
        };

        /// <summary>
        /// Translates a <see cref="V1MetricAggregationPreference"/> to a <see cref="MetricAggregationPreference"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static MetricAggregationPreference ToApi(V1MetricAggregationPreference source) => source switch
        {
            V1MetricAggregationPreference.Total => MetricAggregationPreference.Total,
            V1MetricAggregationPreference.Sum => MetricAggregationPreference.Sum,
            V1MetricAggregationPreference.BucketSum => MetricAggregationPreference.BucketSum,
            V1MetricAggregationPreference.Min => MetricAggregationPreference.Min,
            V1MetricAggregationPreference.Mean => MetricAggregationPreference.Mean,
            V1MetricAggregationPreference.Max => MetricAggregationPreference.Max,
            V1MetricAggregationPreference.Percentiles => MetricAggregationPreference.Percentiles,
            _ => throw new NotImplementedException(),
        };

    }

}
