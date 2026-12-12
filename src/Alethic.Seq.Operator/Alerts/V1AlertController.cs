using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.AppInstances;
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

using Seq.Api;
using Seq.Api.Client;
using Seq.Api.Model.Alerting;
using Seq.Api.Model.Shared;
using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// Reconciles <see cref="V1Alert"/> resources with alerts in the Seq instance each one references: creates or
    /// attaches to the alert, applies the configuration to it, mirrors it in the status, and deletes it from Seq when the
    /// resource is deleted.
    /// </summary>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1Alert), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Signal), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1AppInstance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1AlertController :
        V1InstanceEntityController<V1Alert, V1AlertSpec, V1AlertStatus, V1AlertConf, V1AlertInfo>,
        IEntityController<V1Alert>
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
        public V1AlertController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1AlertController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "Alert";

        /// <inheritdoc />
        protected override Task<bool> CanAttachFromAsync(V1Instance instance, V1Alert entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.Alerts?.Attach, cancellationToken);

        /// <inheritdoc />
        protected override Task<bool> CanCreateFromAsync(V1Instance instance, V1Alert entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.Alerts?.Create, cancellationToken);

        /// <inheritdoc />
        protected override async Task<V1AlertInfo?> GetAsync(V1Alert entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.Alerts.FindAsync(id, cancellationToken), entity.Spec.Conf?.NotificationChannels);
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override Task<string?> ValidateUpdateAsync(V1Instance instance, V1Alert entity, V1AlertConf? conf, CancellationToken cancellationToken)
        {
            return Task.FromResult(conf?.Validate());
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateCreateAsync(V1Instance instance, V1Alert entity, V1AlertConf? conf, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(conf?.Title))
                return "title is required to create an alert";

            return await base.ValidateCreateAsync(instance, entity, conf, cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1Alert entity, SeqConnection api, V1AlertConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            // start from the server's defaults, so that whatever the spec leaves out is what Seq would choose
            var data = await api.Alerts.TemplateAsync(cancellationToken: cancellationToken);

            // shared rather than personal to whichever user the operator is signed in as
            data.OwnerId = null;

            string? hash = null;
            if (conf is not null)
                hash = (await ApplyToApiAsync(instance, entity, api, data, conf, true, cancellationToken)).Hash;

            Logger.LogInformation("{EntityTypeName} creating Alert in Seq.", EntityTypeName);
            var self = await api.Alerts.AddAsync(data, cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully created Alert in Seq with id: {Id}", EntityTypeName, self.Id);

            entity.Status.LastAppliedHash = hash;
            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1Alert entity, SeqConnection api, string id, V1AlertInfo? info, V1AlertConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null)
                return;

            var data = await api.Alerts.FindAsync(id, cancellationToken);
            var result = await ApplyToApiAsync(instance, entity, api, data, conf, false, cancellationToken);
            if (result.Changed)
            {
                Logger.LogInformation("{EntityTypeName} updating Alert in Seq with id: {Id}", EntityTypeName, id);
                await api.Alerts.UpdateAsync(data, cancellationToken);
                Logger.LogInformation("{EntityTypeName} successfully updated Alert in Seq with id: {Id}", EntityTypeName, id);

                // a Seq without an alert's dataSource and joins drops them, and the alert would otherwise be rewritten
                // on every reconcile without anything saying why
                if ((conf.DataSource is not null || conf.Joins is not null) && KeepsDataSourceAndJoins(await api.Alerts.FindAsync(id, cancellationToken), conf) == false)
                    throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} could not be applied: Seq did not keep the alert's dataSource and joins. They need a Seq version that supports them.");
            }

            if (result.Hash is not null)
                entity.Status.LastAppliedHash = result.Hash;
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} deleting Alert from Seq with ID: {Id} (reason: Kubernetes entity deleted)", EntityTypeName, id);
            await api.Alerts.RemoveAsync(await api.Alerts.FindAsync(id, cancellationToken), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully deleted Alert from Seq with ID: {Id}", EntityTypeName, id);
        }

        /// <summary>
        /// Resolves the references in <paramref name="conf"/> and applies it to <paramref name="target"/>. Returns whether
        /// anything changed, and the hash of the app setting overrides to record, if the configuration sets channels.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="api"></param>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <param name="creating">Whether <paramref name="target"/> is a new alert, which has none of the overrides yet.</param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<(bool Changed, string? Hash)> ApplyToApiAsync(V1Instance instance, V1Alert entity, SeqConnection api, AlertEntity target, V1AlertConf conf, bool creating, CancellationToken cancellationToken)
        {
            var signal = conf.SignalExpression is { } expression ? await ResolveSignalExpressionAsync(instance, entity, expression, cancellationToken) : null;

            List<ResolvedNotificationChannel>? channels = null;
            string? hash = null;
            if (conf.NotificationChannels is { } sources)
            {
                channels = new List<ResolvedNotificationChannel>(sources.Count);
                foreach (var channel in sources)
                {
                    var appInstanceId = await ResolveReferenceIdAsync<V1AppInstance>(instance, entity, "AppInstance", channel.AppInstanceRef!, i => i.Spec.InstanceRef, i => i.Status?.Id, i => i.Status?.Server, cancellationToken);
                    var overrides = channel.AppSettingOverrides is { } o ? await ResolveSettingsAsync(entity, o, cancellationToken) : null;
                    channels.Add(new ResolvedNotificationChannel(appInstanceId, overrides));
                }

                hash = AppSettingValues.Hash(channels.Select((i, n) => $"{n}:{i.AppInstanceId}:{i.Overrides?.Hash}"));
            }

            var changed = ApplyToApi(target, conf, signal, channels, creating || (hash is not null && hash != entity.Status.LastAppliedHash));
            return (changed, hash);
        }

        /// <summary>
        /// Translates a <see cref="AlertEntity"/> to a <see cref="V1AlertInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <param name="channels">The configured channels. Status shows an override's value only where one of them gives
        /// it as a plain value.</param>
        /// <returns></returns>
        internal static V1AlertInfo ToInfo(AlertEntity source, IList<V1AlertNotificationChannel>? channels)
        {
            var plainValues = AppSettingValues.PlainValues((channels ?? []).SelectMany(i => i?.AppSettingOverrides ?? []));

            return new V1AlertInfo()
            {
                Title = source.Title,
                Description = source.Description,
                OwnerId = source.OwnerId,
                Protected = source.IsProtected,
                Disabled = source.IsDisabled,
                DataSource = SeqApiMapping.ToInfo(source.DataSource),
                Joins = (source.Joins ?? []).Select(V1Join.ToInfo).ToList(),
                SignalExpression = SignalExpressions.ToInfo(source.SignalExpression),
                Where = source.Where,
                GroupBy = source.GroupBy.Select(i => new V1AlertGroupingColumn() { Label = i.Label, Value = i.Value, CaseInsensitive = i.IsCaseInsensitive }).ToList(),
                TimeGrouping = Durations.Format(source.TimeGrouping),
                Select = source.Select.Select(i => new V1AlertSelectColumn() { Label = i.Label, Value = i.Value, }).ToList(),
                Having = source.Having,
                NotificationLevel = SeqApiMapping.ToInfo(source.NotificationLevel),
                NotificationProperties = EventPropertyValues.ToDictionary(source.NotificationProperties),
                NotificationChannels = source.NotificationChannels.Select(i => ToInfo(i, plainValues)).ToList(),
                SuppressionTime = Durations.Format(source.SuppressionTime),
            };
        }

        /// <summary>
        /// Translates a <see cref="NotificationChannelPart"/> to a <see cref="V1AlertNotificationChannelInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <param name="plainValues">The plain values the configured channels give each override.</param>
        /// <returns></returns>
        static V1AlertNotificationChannelInfo ToInfo(NotificationChannelPart source, IReadOnlyDictionary<string, HashSet<string>> plainValues) => new V1AlertNotificationChannelInfo()
        {
            Id = source.Id,
            AppInstanceId = source.NotificationAppInstanceId,
            Message = source.NotificationMessage,
            IncludeContributingEvents = source.IncludeContributingEvents,
            IncludedContributingEventLimit = source.IncludedContributingEventLimit,
            AppSettingOverrides = AppSettingValues.Redact(ToNullable(source.NotificationAppSettingOverrides), plainValues),
        };

        /// <summary>
        /// Copies <paramref name="source"/> to a dictionary with nullable values, the form <see cref="AppSettingValues"/>
        /// works with. A <c>null</c> source gives an empty dictionary.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static Dictionary<string, string?> ToNullable(Dictionary<string, string>? source)
        {
            return source?.ToDictionary(i => i.Key, i => (string?)i.Value) ?? [];
        }

        /// <summary>
        /// Returns whether <paramref name="actual"/>, the alert as Seq has it after an update, kept the data source and
        /// joins <paramref name="conf"/> sets. A Seq version without them drops them.
        /// </summary>
        /// <param name="actual"></param>
        /// <param name="conf"></param>
        /// <returns></returns>
        internal static bool KeepsDataSourceAndJoins(AlertEntity actual, V1AlertConf conf)
        {
            if (conf.DataSource is V1DataSource dataSource && actual.DataSource != SeqApiMapping.ToApi(dataSource))
                return false;

            if (conf.Joins is { } joins && V1Join.AreEqual(joins.Select(i => i.ToApi()).ToList(), actual.Joins) == false)
                return false;

            return true;
        }

        /// <summary>
        /// Applies <paramref name="conf"/> to <paramref name="target"/>, and returns whether anything changed. Fields the
        /// configuration leaves out are left as they are. <paramref name="signal"/> is the resolved
        /// <see cref="V1AlertConf.SignalExpression"/>, and <paramref name="channels"/> the resolved
        /// <see cref="V1AlertConf.NotificationChannels"/>; each is used only if the configuration sets it.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <param name="signal"></param>
        /// <param name="channels"></param>
        /// <param name="overridesChanged">Whether the app setting overrides have changed since they were last sent, in ways Seq cannot show.</param>
        /// <returns></returns>
        internal static bool ApplyToApi(AlertEntity target, V1AlertConf conf, SignalExpressionPart? signal, IReadOnlyList<ResolvedNotificationChannel>? channels, bool overridesChanged)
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

            if (conf.Disabled is bool isDisabled && target.IsDisabled != isDisabled)
            {
                target.IsDisabled = isDisabled;
                changed = true;
            }

            if (conf.DataSource is V1DataSource dataSource && target.DataSource != SeqApiMapping.ToApi(dataSource))
            {
                target.DataSource = SeqApiMapping.ToApi(dataSource);
                changed = true;
            }

            if (conf.Joins is { } joins)
            {
                var desired = joins.Select(i => i.ToApi()).ToList();
                if (V1Join.AreEqual(desired, target.Joins) == false)
                {
                    target.Joins = desired;
                    changed = true;
                }
            }

            if (conf.SignalExpression is not null && SignalExpressions.ToInfo(target.SignalExpression) != SignalExpressions.ToInfo(signal))
            {
                target.SignalExpression = signal;
                changed = true;
            }

            // Seq trims expressions and labels, so they are compared and sent trimmed
            if (conf.Where is not null && EmptyToNull(target.Where) != EmptyToNull(conf.Where.Trim()))
            {
                target.Where = EmptyToNull(conf.Where.Trim());
                changed = true;
            }

            if (conf.GroupBy is { } groupBy)
            {
                var desired = groupBy.Select(i => new GroupingColumnPart() { Value = i.Value?.Trim(), Label = i.Label?.Trim(), IsCaseInsensitive = i.CaseInsensitive ?? false }).ToList();
                if (desired.Count != target.GroupBy.Count || desired.Zip(target.GroupBy).Any(i => i.First.Value != i.Second.Value || i.First.Label != i.Second.Label || i.First.IsCaseInsensitive != i.Second.IsCaseInsensitive))
                {
                    target.GroupBy = desired;
                    changed = true;
                }
            }

            if (conf.TimeGrouping is { } timeGroupingText && Durations.TryParse(timeGroupingText, out var timeGrouping) && target.TimeGrouping != timeGrouping)
            {
                target.TimeGrouping = timeGrouping;
                changed = true;
            }

            if (conf.Select is { } select)
            {
                var desired = select.Select(i => new ColumnPart() { Value = i.Value?.Trim(), Label = i.Label?.Trim() }).ToList();
                if (desired.Count != target.Select.Count || desired.Zip(target.Select).Any(i => i.First.Value != i.Second.Value || i.First.Label != i.Second.Label))
                {
                    target.Select = desired;
                    changed = true;
                }
            }

            if (conf.Having is not null && EmptyToNull(target.Having) != EmptyToNull(conf.Having.Trim()))
            {
                target.Having = EmptyToNull(conf.Having.Trim());
                changed = true;
            }

            if (conf.NotificationLevel is Shared.V1LogEventLevel level && target.NotificationLevel != SeqApiMapping.ToApi(level))
            {
                target.NotificationLevel = SeqApiMapping.ToApi(level);
                changed = true;
            }

            if (conf.NotificationProperties is { } properties && EventPropertyValues.AreEqual(EventPropertyValues.ToDictionary(target.NotificationProperties), properties) == false)
            {
                target.NotificationProperties = EventPropertyValues.ToApi(properties);
                changed = true;
            }

            if (conf.NotificationChannels is { } sources)
            {
                if (channels is null || channels.Count != sources.Count)
                    throw new ArgumentException("A resolved channel is required for each notification channel.", nameof(channels));

                changed |= ApplyToApi(target.NotificationChannels, sources, channels, overridesChanged);
            }

            if (conf.SuppressionTime is { } suppressionTimeText && Durations.TryParse(suppressionTimeText, out var suppressionTime) && target.SuppressionTime != suppressionTime)
            {
                target.SuppressionTime = suppressionTime;
                changed = true;
            }

            return changed;
        }

        /// <summary>
        /// Makes <paramref name="target"/> the channels in <paramref name="source"/>, and returns whether anything changed.
        /// Each channel takes the place of one Seq has that sends to the same app instance: the one in the same position
        /// if it does, or else the first such one not already taken. It keeps that channel's ID, which tells Seq to carry
        /// over the sensitive settings it never returns, and the fields the source leaves out keep their values. So
        /// inserting, removing or reordering channels loses nothing from the others.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="source"></param>
        /// <param name="resolved"></param>
        /// <param name="overridesChanged"></param>
        /// <returns></returns>
        static bool ApplyToApi(List<NotificationChannelPart> target, IList<V1AlertNotificationChannel> source, IReadOnlyList<ResolvedNotificationChannel> resolved, bool overridesChanged)
        {
            var desired = new List<NotificationChannelPart>(source.Count);
            var changed = overridesChanged || source.Count != target.Count;
            var existing = MatchChannels(target, resolved.Select(i => i.AppInstanceId).ToList());

            for (var i = 0; i < source.Count; i++)
            {
                var src = source[i];
                var appInstanceId = resolved[i].AppInstanceId;

                var channel = new NotificationChannelPart()
                {
                    Id = existing[i]?.Id,
                    NotificationAppInstanceId = appInstanceId,
                    NotificationMessage = src.Message is { } message ? EmptyToNull(message) : existing[i]?.NotificationMessage,
                    IncludeContributingEvents = src.IncludeContributingEvents ?? existing[i]?.IncludeContributingEvents ?? false,
                    IncludedContributingEventLimit = src.IncludedContributingEventLimit is int limit ? (uint)limit : existing[i]?.IncludedContributingEventLimit,
                    NotificationAppSettingOverrides = resolved[i].Overrides is { } overrides
                        ? overrides.Values.Where(i => i.Value is not null).ToDictionary(i => i.Key, i => i.Value!)
                        : existing[i]?.NotificationAppSettingOverrides ?? new Dictionary<string, string>(),
                };

                if (i >= target.Count || AreEqual(channel, target[i]) == false)
                    changed = true;

                desired.Add(channel);
            }

            if (changed == false)
                return false;

            target.Clear();
            target.AddRange(desired);
            return true;
        }

        /// <summary>
        /// Returns, for each desired app instance, the channel Seq has that a desired channel to it takes the place of, or
        /// <c>null</c> if there is none: the channel in the same position if it sends to the same app instance, or else
        /// the first channel to that app instance no other desired channel has taken.
        /// </summary>
        /// <param name="target">The channels Seq has.</param>
        /// <param name="appInstanceIds">The app instance each desired channel sends to, in order.</param>
        /// <returns></returns>
        internal static NotificationChannelPart?[] MatchChannels(IReadOnlyList<NotificationChannelPart> target, IReadOnlyList<string> appInstanceIds)
        {
            var result = new NotificationChannelPart?[appInstanceIds.Count];
            var taken = new bool[target.Count];

            for (var i = 0; i < appInstanceIds.Count && i < target.Count; i++)
            {
                if (target[i].NotificationAppInstanceId == appInstanceIds[i])
                {
                    result[i] = target[i];
                    taken[i] = true;
                }
            }

            for (var i = 0; i < appInstanceIds.Count; i++)
            {
                if (result[i] is not null)
                    continue;

                for (var j = 0; j < target.Count; j++)
                {
                    if (taken[j] == false && target[j].NotificationAppInstanceId == appInstanceIds[i])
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
        /// Returns whether the channel Seq has is the desired one. Overrides Seq does not return match any desired value.
        /// </summary>
        /// <param name="desired"></param>
        /// <param name="actual"></param>
        /// <returns></returns>
        static bool AreEqual(NotificationChannelPart desired, NotificationChannelPart actual)
        {
            return desired.Id == actual.Id
                && desired.NotificationAppInstanceId == actual.NotificationAppInstanceId
                && EmptyToNull(desired.NotificationMessage) == EmptyToNull(actual.NotificationMessage)
                && desired.IncludeContributingEvents == actual.IncludeContributingEvents
                && desired.IncludedContributingEventLimit == actual.IncludedContributingEventLimit
                && AppSettingValues.AreEqual(ToNullable(actual.NotificationAppSettingOverrides), ToNullable(desired.NotificationAppSettingOverrides));
        }

    }

    /// <summary>
    /// A notification channel with its references resolved.
    /// </summary>
    /// <param name="AppInstanceId">The ID of the app instance in Seq.</param>
    /// <param name="Overrides">The app setting overrides, if the channel sets them.</param>
    record ResolvedNotificationChannel(string AppInstanceId, ResolvedAppSettings? Overrides);

}
