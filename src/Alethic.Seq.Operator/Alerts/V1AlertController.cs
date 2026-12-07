using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Options;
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
using Seq.Api.Model.AppInstances;
using Seq.Api.Model.Shared;
using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.Alerts
{

    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1Alert), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Signal), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1AlertController :
        V1InstanceEntityController<V1Alert, V1AlertSpec, V1AlertStatus, AlertConf, AlertInfo>,
        IEntityController<V1Alert>
    {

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
        protected override async Task<AlertInfo?> GetAsync(V1Alert entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.Alerts.FindAsync(id, cancellationToken));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override Task<string?> ValidateUpdateAsync(V1Instance instance, V1Alert entity, AlertConf? conf, CancellationToken cancellationToken)
        {
            return Task.FromResult(conf?.Validate());
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateCreateAsync(V1Instance instance, V1Alert entity, AlertConf? conf, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(conf?.Title))
                return "title is required to create an alert";

            return await base.ValidateCreateAsync(instance, entity, conf, cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1Alert entity, SeqConnection api, AlertConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            // start from the server's defaults, so that whatever the spec leaves out is what Seq would choose
            var data = await api.Alerts.TemplateAsync(cancellationToken: cancellationToken);

            // shared rather than personal to whichever user the operator is signed in as
            data.OwnerId = null;

            if (conf is not null)
                await ApplyToApiAsync(instance, entity, api, data, conf, cancellationToken);

            Logger.LogInformation("{EntityTypeName} creating Alert in Seq.", EntityTypeName);
            var self = await api.Alerts.AddAsync(data, cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully created Alert in Seq with id: {Id}", EntityTypeName, self.Id);
            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1Alert entity, SeqConnection api, string id, AlertInfo? info, AlertConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null)
                return;

            var data = await api.Alerts.FindAsync(id, cancellationToken);
            if (await ApplyToApiAsync(instance, entity, api, data, conf, cancellationToken))
            {
                Logger.LogInformation("{EntityTypeName} updating Alert in Seq with id: {Id}", EntityTypeName, id);
                await api.Alerts.UpdateAsync(data, cancellationToken);
                Logger.LogInformation("{EntityTypeName} successfully updated Alert in Seq with id: {Id}", EntityTypeName, id);
            }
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
        /// anything changed.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="api"></param>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<bool> ApplyToApiAsync(V1Instance instance, V1Alert entity, SeqConnection api, AlertEntity target, AlertConf conf, CancellationToken cancellationToken)
        {
            var signal = conf.Signals is { } signals ? ToSignalExpression(await ResolveSignalIdsAsync(instance, entity, signals, cancellationToken)) : null;
            var appInstanceIds = conf.NotificationChannels is { } channels ? await ResolveAppInstanceIdsAsync(entity, api, channels, cancellationToken) : null;
            return ApplyToApi(target, conf, signal, appInstanceIds);
        }

        /// <summary>
        /// Resolves each of the alert's signals to its ID in Seq.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="signals"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<List<string>> ResolveSignalIdsAsync(V1Instance instance, V1Alert entity, IList<AlertSignal> signals, CancellationToken cancellationToken)
        {
            var ids = new List<string>(signals.Count);

            foreach (var signal in signals)
            {
                if (signal.Id is { } id)
                {
                    ids.Add(id);
                    continue;
                }

                if (signal.SignalRef is not { Name: { } name } signalRef)
                    throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: a signal sets neither id nor signalRef.");

                var ns = signalRef.Namespace ?? entity.Namespace();

                // read past the lookup cache: the ID appears in the Signal's status only once it has been created in Seq
                var resource = await Kube.GetAsync<V1Signal>(name, ns, cancellationToken: cancellationToken);
                if (resource is null)
                    throw new RetryException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} references Signal {ns}/{name}, which does not exist.");

                // a signal ID means nothing to any other Seq server
                var signalInstanceName = resource.Spec.InstanceRef?.Name;
                var signalInstanceNamespace = resource.Spec.InstanceRef?.Namespace ?? resource.Namespace();
                if (signalInstanceName != instance.Name() || signalInstanceNamespace != instance.Namespace())
                    throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: Signal {ns}/{name} belongs to Seq instance {signalInstanceNamespace}/{signalInstanceName}, not {instance.Namespace()}/{instance.Name()}.");

                if (string.IsNullOrWhiteSpace(resource.Status?.Id))
                    throw new RetryException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} references Signal {ns}/{name}, which has not been created in Seq yet.");

                ids.Add(resource.Status.Id);
            }

            return ids;
        }

        /// <summary>
        /// Resolves each notification channel's app instance to its ID in Seq.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="api"></param>
        /// <param name="channels"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<List<string>> ResolveAppInstanceIdsAsync(V1Alert entity, SeqConnection api, IList<AlertNotificationChannel> channels, CancellationToken cancellationToken)
        {
            var ids = new List<string>(channels.Count);
            List<AppInstanceEntity>? appInstances = null;

            foreach (var channel in channels)
            {
                if (channel.AppInstanceId is { } id)
                {
                    ids.Add(id);
                    continue;
                }

                appInstances ??= await api.AppInstances.ListAsync(cancellationToken);
                var matches = appInstances.Where(i => i.Title == channel.AppInstanceTitle).ToList();
                if (matches.Count == 0)
                    throw new RetryException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} sends notifications to app instance '{channel.AppInstanceTitle}', which does not exist in Seq.");
                if (matches.Count > 1)
                    throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: {matches.Count} app instances in Seq are titled '{channel.AppInstanceTitle}'; name one by appInstanceId instead.");

                ids.Add(matches[0].Id);
            }

            return ids;
        }

        /// <summary>
        /// Combines signal IDs into the expression matching events in all of them, or <c>null</c> for none.
        /// </summary>
        /// <param name="ids"></param>
        /// <returns></returns>
        internal static SignalExpressionPart? ToSignalExpression(IReadOnlyList<string> ids)
        {
            return ids.Count == 0 ? null : ids.Select(SignalExpressionPart.Signal).Aggregate(SignalExpressionPart.Intersection);
        }

        /// <summary>
        /// Writes a signal expression in Seq's notation, or <c>null</c> if it selects every event.
        /// </summary>
        /// <param name="expression"></param>
        /// <returns></returns>
        internal static string? ToInfo(SignalExpressionPart? expression)
        {
            return expression is null || expression.Kind == SignalExpressionKind.None ? null : expression.ToString();
        }

        /// <summary>
        /// Translates a <see cref="AlertEntity"/> to a <see cref="AlertInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static AlertInfo ToInfo(AlertEntity source)
        {
            return new AlertInfo()
            {
                Title = source.Title,
                Description = source.Description,
                OwnerId = source.OwnerId,
                IsProtected = source.IsProtected,
                IsDisabled = source.IsDisabled,
                SignalExpression = ToInfo(source.SignalExpression),
                Where = source.Where,
                GroupBy = source.GroupBy.Select(i => new AlertGroupingColumn() { Label = i.Label, Value = i.Value, CaseInsensitive = i.IsCaseInsensitive }).ToList(),
                TimeGrouping = source.TimeGrouping.ToString(),
                Select = source.Select.Select(i => new AlertSelectColumn() { Label = i.Label, Value = i.Value, }).ToList(),
                Having = source.Having,
                NotificationLevel = ToInfo(source.NotificationLevel),
                NotificationProperties = ToDictionary(source.NotificationProperties),
                NotificationChannels = source.NotificationChannels.Select(ToInfo).ToList(),
                SuppressionTime = source.SuppressionTime.ToString(),
            };
        }

        /// <summary>
        /// Translates a <see cref="NotificationChannelPart"/> to a <see cref="AlertNotificationChannelInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static AlertNotificationChannelInfo ToInfo(NotificationChannelPart source) => new AlertNotificationChannelInfo()
        {
            Id = source.Id,
            AppInstanceId = source.NotificationAppInstanceId,
            Message = source.NotificationMessage,
            IncludeContributingEvents = source.IncludeContributingEvents,
            IncludedContributingEventLimit = source.IncludedContributingEventLimit,
            AppSettingOverrides = source.NotificationAppSettingOverrides?.ToDictionary(i => i.Key, i => (string?)i.Value),
        };

        /// <summary>
        /// Translates event properties to a dictionary, keeping the first of any properties with the same name.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static Dictionary<string, string?> ToDictionary(IEnumerable<EventPropertyPart> source)
        {
            return source.GroupBy(i => i.Name).ToDictionary(i => i.Key, i => Convert.ToString(i.First().Value, CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Translates a <see cref="global::Seq.Api.Model.LogEvents.LogEventLevel"/> to a <see cref="Shared.LogEventLevel"/>.
        /// </summary>
        /// <param name="level"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        static Shared.LogEventLevel ToInfo(global::Seq.Api.Model.LogEvents.LogEventLevel level) => level switch
        {
            global::Seq.Api.Model.LogEvents.LogEventLevel.Verbose => Shared.LogEventLevel.Verbose,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Debug => Shared.LogEventLevel.Debug,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Information => Shared.LogEventLevel.Information,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Warning => Shared.LogEventLevel.Warning,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Error => Shared.LogEventLevel.Error,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Fatal => Shared.LogEventLevel.Fatal,
            _ => throw new NotImplementedException(),
        };

        /// <summary>
        /// Translates a <see cref="Shared.LogEventLevel"/> to a <see cref="global::Seq.Api.Model.LogEvents.LogEventLevel"/>.
        /// </summary>
        /// <param name="level"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        static global::Seq.Api.Model.LogEvents.LogEventLevel ToApi(Shared.LogEventLevel level) => level switch
        {
            Shared.LogEventLevel.Verbose => global::Seq.Api.Model.LogEvents.LogEventLevel.Verbose,
            Shared.LogEventLevel.Debug => global::Seq.Api.Model.LogEvents.LogEventLevel.Debug,
            Shared.LogEventLevel.Information => global::Seq.Api.Model.LogEvents.LogEventLevel.Information,
            Shared.LogEventLevel.Warning => global::Seq.Api.Model.LogEvents.LogEventLevel.Warning,
            Shared.LogEventLevel.Error => global::Seq.Api.Model.LogEvents.LogEventLevel.Error,
            Shared.LogEventLevel.Fatal => global::Seq.Api.Model.LogEvents.LogEventLevel.Fatal,
            _ => throw new NotImplementedException(),
        };

        /// <summary>
        /// Applies <paramref name="conf"/> to <paramref name="target"/>, and returns whether anything changed. Fields the
        /// configuration leaves out are left as they are. <paramref name="signal"/> is the resolved
        /// <see cref="AlertConf.Signals"/>, and <paramref name="appInstanceIds"/> the resolved app instance of each of
        /// <see cref="AlertConf.NotificationChannels"/>; each is used only if the configuration sets that list.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <param name="signal"></param>
        /// <param name="appInstanceIds"></param>
        /// <returns></returns>
        internal static bool ApplyToApi(AlertEntity target, AlertConf conf, SignalExpressionPart? signal, IReadOnlyList<string>? appInstanceIds)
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

            if (conf.IsProtected is bool isProtected && target.IsProtected != isProtected)
            {
                target.IsProtected = isProtected;
                changed = true;
            }

            if (conf.IsDisabled is bool isDisabled && target.IsDisabled != isDisabled)
            {
                target.IsDisabled = isDisabled;
                changed = true;
            }

            if (conf.Signals is not null && ToInfo(target.SignalExpression) != ToInfo(signal))
            {
                target.SignalExpression = signal;
                changed = true;
            }

            if (conf.Where is not null && EmptyToNull(target.Where) != EmptyToNull(conf.Where))
            {
                target.Where = EmptyToNull(conf.Where);
                changed = true;
            }

            if (conf.GroupBy is { } groupBy)
            {
                var desired = groupBy.Select(i => new GroupingColumnPart() { Value = i.Value, Label = i.Label, IsCaseInsensitive = i.CaseInsensitive ?? false }).ToList();
                if (desired.Count != target.GroupBy.Count || desired.Zip(target.GroupBy).Any(i => i.First.Value != i.Second.Value || i.First.Label != i.Second.Label || i.First.IsCaseInsensitive != i.Second.IsCaseInsensitive))
                {
                    target.GroupBy = desired;
                    changed = true;
                }
            }

            if (conf.TimeGrouping is { } timeGroupingText && AlertConf.TryParseTimeSpan(timeGroupingText, out var timeGrouping) && target.TimeGrouping != timeGrouping)
            {
                target.TimeGrouping = timeGrouping;
                changed = true;
            }

            if (conf.Select is { } select)
            {
                var desired = select.Select(i => new ColumnPart() { Value = i.Value, Label = i.Label }).ToList();
                if (desired.Count != target.Select.Count || desired.Zip(target.Select).Any(i => i.First.Value != i.Second.Value || i.First.Label != i.Second.Label))
                {
                    target.Select = desired;
                    changed = true;
                }
            }

            if (conf.Having is not null && EmptyToNull(target.Having) != EmptyToNull(conf.Having))
            {
                target.Having = EmptyToNull(conf.Having);
                changed = true;
            }

            if (conf.NotificationLevel is Shared.LogEventLevel level && target.NotificationLevel != ToApi(level))
            {
                target.NotificationLevel = ToApi(level);
                changed = true;
            }

            if (conf.NotificationProperties is { } properties && AreEqual(ToDictionary(target.NotificationProperties), properties) == false)
            {
                target.NotificationProperties = properties.Select(i => new EventPropertyPart(i.Key, i.Value)).ToList();
                changed = true;
            }

            if (conf.NotificationChannels is { } channels)
            {
                if (appInstanceIds is null || appInstanceIds.Count != channels.Count)
                    throw new ArgumentException("An app instance ID is required for each notification channel.", nameof(appInstanceIds));

                changed |= ApplyToApi(target.NotificationChannels, channels, appInstanceIds);
            }

            if (conf.SuppressionTime is { } suppressionTimeText && AlertConf.TryParseTimeSpan(suppressionTimeText, out var suppressionTime) && target.SuppressionTime != suppressionTime)
            {
                target.SuppressionTime = suppressionTime;
                changed = true;
            }

            return changed;
        }

        /// <summary>
        /// Makes <paramref name="target"/> the channels in <paramref name="source"/>, and returns whether anything changed.
        /// A channel takes the place of the one in the same position: if that one sends to the same app instance, it
        /// keeps its ID, which tells Seq to carry over the sensitive settings it never returns, and the fields the
        /// source leaves out keep their values.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="source"></param>
        /// <param name="appInstanceIds"></param>
        /// <returns></returns>
        static bool ApplyToApi(List<NotificationChannelPart> target, IList<AlertNotificationChannel> source, IReadOnlyList<string> appInstanceIds)
        {
            var desired = new List<NotificationChannelPart>(source.Count);

            for (var i = 0; i < source.Count; i++)
            {
                var src = source[i];
                var appInstanceId = appInstanceIds[i];
                var existing = i < target.Count && target[i].NotificationAppInstanceId == appInstanceId ? target[i] : null;

                desired.Add(new NotificationChannelPart()
                {
                    Id = existing?.Id,
                    NotificationAppInstanceId = appInstanceId,
                    NotificationMessage = src.Message is { } message ? EmptyToNull(message) : existing?.NotificationMessage,
                    IncludeContributingEvents = src.IncludeContributingEvents ?? existing?.IncludeContributingEvents ?? false,
                    IncludedContributingEventLimit = src.IncludedContributingEventLimit is int limit ? (uint)limit : existing?.IncludedContributingEventLimit,
                    NotificationAppSettingOverrides = src.AppSettingOverrides is { } overrides
                        ? overrides.ToDictionary(i => i.Key, i => i.Value!)
                        : existing?.NotificationAppSettingOverrides ?? new Dictionary<string, string>(),
                });
            }

            if (desired.Count == target.Count && desired.Zip(target).All(i => AreEqual(i.First, i.Second)))
                return false;

            target.Clear();
            target.AddRange(desired);
            return true;
        }

        /// <summary>
        /// Returns whether two notification channels are the same.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        static bool AreEqual(NotificationChannelPart a, NotificationChannelPart b)
        {
            return a.Id == b.Id
                && a.NotificationAppInstanceId == b.NotificationAppInstanceId
                && EmptyToNull(a.NotificationMessage) == EmptyToNull(b.NotificationMessage)
                && a.IncludeContributingEvents == b.IncludeContributingEvents
                && a.IncludedContributingEventLimit == b.IncludedContributingEventLimit
                && AreEqual(a.NotificationAppSettingOverrides?.ToDictionary(i => i.Key, i => (string?)i.Value) ?? [], b.NotificationAppSettingOverrides?.ToDictionary(i => i.Key, i => (string?)i.Value) ?? []);
        }

        /// <summary>
        /// Returns whether two dictionaries hold the same entries.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        static bool AreEqual(IDictionary<string, string?> a, IDictionary<string, string?> b)
        {
            return a.Count == b.Count && a.All(i => b.TryGetValue(i.Key, out var value) && value == i.Value);
        }

    }

}
