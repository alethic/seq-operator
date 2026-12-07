using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Apps;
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
using Seq.Api.Model.AppInstances;
using Seq.Api.Model.Inputs;
using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.AppInstances
{

    /// <summary>
    /// Reconciles <see cref="V1AppInstance"/> resources with app instances in the Seq instance each one references:
    /// creates the app instance, applies the configuration to it, mirrors it in the status, and deletes it from Seq
    /// when the resource is deleted.
    /// </summary>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1AppInstance), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1App), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1Signal), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1AppInstanceController :
        V1InstanceEntityController<V1AppInstance, V1AppInstanceSpec, V1AppInstanceStatus, AppInstanceConf, AppInstanceInfo>,
        IEntityController<V1AppInstance>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="kube"></param>
        /// <param name="cache"></param>
        /// <param name="lookup"></param>
        /// <param name="options"></param>
        /// <param name="logger"></param>
        public V1AppInstanceController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1AppInstanceController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "AppInstance";

        /// <inheritdoc />
        protected override Task<bool> CanAttachFromAsync(V1Instance instance, V1AppInstance entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.AppInstances?.Attach, cancellationToken);

        /// <inheritdoc />
        protected override Task<bool> CanCreateFromAsync(V1Instance instance, V1AppInstance entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.AppInstances?.Create, cancellationToken);

        /// <inheritdoc />
        protected override async Task<AppInstanceInfo?> GetAsync(V1AppInstance entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.AppInstances.FindAsync(id, cancellationToken), AppSettingValues.FromSecrets(entity.Spec.Conf?.Settings));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override Task<string?> ValidateUpdateAsync(V1Instance instance, V1AppInstance entity, AppInstanceConf? conf, CancellationToken cancellationToken)
        {
            return Task.FromResult(conf?.Validate());
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateCreateAsync(V1Instance instance, V1AppInstance entity, AppInstanceConf? conf, CancellationToken cancellationToken)
        {
            if (conf?.AppRef is null && conf?.AppId is null)
                return "appRef or appId is required to create an app instance";

            if (string.IsNullOrWhiteSpace(conf.Title))
                return "title is required to create an app instance";

            return await base.ValidateCreateAsync(instance, entity, conf, cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1AppInstance entity, SeqConnection api, AppInstanceConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null || await ResolveAppIdAsync(instance, entity, conf, cancellationToken) is not { } appId)
                throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: appRef or appId is required to create an app instance.");

            // start from the app's defaults, so that whatever the spec leaves out is what Seq would choose
            var data = await api.AppInstances.TemplateAsync(appId, cancellationToken);

            var settings = conf.Settings is { } s ? await ResolveSettingsAsync(entity, s, cancellationToken) : null;
            var signal = conf.StreamedSignalExpression is { } e ? await ResolveSignalExpressionAsync(instance, entity, e, cancellationToken) : null;
            ApplyToApi(data, conf, settings, true, signal);

            Logger.LogInformation("{EntityTypeName} creating app instance in Seq.", EntityTypeName);
            var self = await api.AppInstances.AddAsync(data, cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully created app instance in Seq with id: {Id}", EntityTypeName, self.Id);

            entity.Status.LastAppliedHash = settings?.Hash;
            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1AppInstance entity, SeqConnection api, string id, AppInstanceInfo? info, AppInstanceConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null)
                return;

            var data = await api.AppInstances.FindAsync(id, cancellationToken);

            // an instance belongs to its app for good
            if (await ResolveAppIdAsync(instance, entity, conf, cancellationToken) is { } appId && appId != data.AppId)
                throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is an instance of app {data.AppId}, and cannot become an instance of {appId}; delete it and create it again to change its app.");

            var settings = conf.Settings is { } s ? await ResolveSettingsAsync(entity, s, cancellationToken) : null;
            var signal = conf.StreamedSignalExpression is { } e ? await ResolveSignalExpressionAsync(instance, entity, e, cancellationToken) : null;

            // Seq stores a checkbox the settings leave out as false, which is not a change
            var checkboxes = settings is not null && data.AppId is { } dataAppId ? await GetCheckboxesAsync(api, dataAppId, cancellationToken) : null;

            if (ApplyToApi(data, conf, settings, settings is not null && settings.Hash != entity.Status.LastAppliedHash, signal, checkboxes))
            {
                Logger.LogInformation("{EntityTypeName} updating app instance in Seq with id: {Id}", EntityTypeName, id);
                await api.AppInstances.UpdateAsync(data, cancellationToken);
                Logger.LogInformation("{EntityTypeName} successfully updated app instance in Seq with id: {Id}", EntityTypeName, id);
            }

            if (settings is not null)
                entity.Status.LastAppliedHash = settings.Hash;
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} deleting app instance from Seq with ID: {Id} (reason: Kubernetes entity deleted)", EntityTypeName, id);
            await api.AppInstances.RemoveAsync(await api.AppInstances.FindAsync(id, cancellationToken), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully deleted app instance from Seq with ID: {Id}", EntityTypeName, id);
        }

        /// <summary>
        /// Returns the names of the settings an app defines as checkboxes.
        /// </summary>
        /// <param name="api"></param>
        /// <param name="appId"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        static async Task<IReadOnlySet<string>> GetCheckboxesAsync(SeqConnection api, string appId, CancellationToken cancellationToken)
        {
            var app = await api.Apps.FindAsync(appId, cancellationToken);
            return (app.AvailableSettings ?? []).Where(i => i.Type == "Checkbox").Select(i => i.Name).ToHashSet();
        }

        /// <summary>
        /// Resolves the app the configuration names to its ID in Seq, or returns <c>null</c> if it names none.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="conf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<string?> ResolveAppIdAsync(V1Instance instance, V1AppInstance entity, AppInstanceConf conf, CancellationToken cancellationToken)
        {
            if (conf.AppId is { } appId)
                return appId;

            if (conf.AppRef is { } appRef)
                return await ResolveReferenceIdAsync<V1App>(instance, entity, "App", appRef, i => i.Spec.InstanceRef, i => i.Status?.Id, cancellationToken);

            return null;
        }

        /// <summary>
        /// Translates an <see cref="AppInstanceEntity"/> to an <see cref="AppInstanceInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <param name="fromSecrets">The settings the spec reads from a Secret, whose values status does not show.</param>
        /// <returns></returns>
        internal static AppInstanceInfo ToInfo(AppInstanceEntity source, IReadOnlySet<string> fromSecrets) => new AppInstanceInfo()
        {
            AppId = source.AppId,
            AppName = source.AppName,
            Title = source.Title,
            IsInput = source.IsInput,
            Settings = AppSettingValues.Redact(ToNullable(source.Settings), fromSecrets),
            InvocationOverridableSettings = source.InvocationOverridableSettings?.ToList() ?? [],
            AcceptDirectInvocation = source.AcceptDirectInvocation,
            AcceptPrivilegedInvocation = source.AcceptPrivilegedInvocation,
            AcceptStreamedEvents = source.AcceptStreamedEvents,
            StreamedSignalExpression = SignalExpressions.ToInfo(source.StreamedSignalExpression),
            SuppressionTime = SeqApiMapping.ToInfo(source.SuppressionTime),
            EventsPerSuppressionWindow = source.EventsPerSuppressionWindow,
            InputSettings = source.IsInput == true && source.InputSettings is { } inputSettings ? SeqApiMapping.ToInfo(inputSettings) : null,
        };

        /// <summary>
        /// Copies setting values from Seq into a dictionary whose values may be <c>null</c>, or returns an empty one if
        /// there are none.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        static Dictionary<string, string?> ToNullable(Dictionary<string, string>? source)
        {
            return source?.ToDictionary(i => i.Key, i => (string?)i.Value) ?? [];
        }

        /// <summary>
        /// Applies <paramref name="conf"/> to <paramref name="target"/>, and returns whether anything changed. Fields the
        /// configuration leaves out are left as they are.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <param name="settings">The resolved <see cref="AppInstanceConf.Settings"/>, used if the configuration sets them.</param>
        /// <param name="settingsChanged">Whether the settings have changed since they were last sent, in ways Seq cannot show.</param>
        /// <param name="signal">The resolved <see cref="AppInstanceConf.StreamedSignalExpression"/>, used if the configuration sets it.</param>
        /// <param name="checkboxes">The settings the app defines as checkboxes, if known.</param>
        /// <returns></returns>
        internal static bool ApplyToApi(AppInstanceEntity target, AppInstanceConf conf, ResolvedAppSettings? settings, bool settingsChanged, SignalExpressionPart? signal, IReadOnlySet<string>? checkboxes = null)
        {
            var changed = false;

            if (conf.Title is not null && target.Title != conf.Title)
            {
                target.Title = conf.Title;
                changed = true;
            }

            if (conf.Settings is not null && settings is not null)
            {
                // Seq returns a sensitive value as a placeholder, which matches whatever the spec has; a changed hash
                // is the only sign such a value has changed, and then every value is sent again
                if (settingsChanged || AppSettingValues.AreEqual(ToNullable(target.Settings), settings.Values, checkboxes) == false)
                {
                    target.Settings = settings.Values.Where(i => i.Value is not null).ToDictionary(i => i.Key, i => i.Value!);
                    changed = true;
                }
            }

            if (conf.InvocationOverridableSettings is { } overridable)
            {
                var actual = target.InvocationOverridableSettings ?? [];
                if (actual.Count != overridable.Count || actual.ToHashSet().SetEquals(overridable) == false)
                {
                    target.InvocationOverridableSettings = overridable.ToList();
                    changed = true;
                }
            }

            if (conf.AcceptDirectInvocation is bool acceptDirectInvocation && target.AcceptDirectInvocation != acceptDirectInvocation)
            {
                target.AcceptDirectInvocation = acceptDirectInvocation;
                changed = true;
            }

            if (conf.AcceptPrivilegedInvocation is bool acceptPrivilegedInvocation && target.AcceptPrivilegedInvocation != acceptPrivilegedInvocation)
            {
                target.AcceptPrivilegedInvocation = acceptPrivilegedInvocation;
                changed = true;
            }

            if (conf.AcceptStreamedEvents is bool acceptStreamedEvents && target.AcceptStreamedEvents != acceptStreamedEvents)
            {
                target.AcceptStreamedEvents = acceptStreamedEvents;
                changed = true;
            }

            if (conf.StreamedSignalExpression is not null && SignalExpressions.ToInfo(target.StreamedSignalExpression) != SignalExpressions.ToInfo(signal))
            {
                target.StreamedSignalExpression = signal;
                changed = true;
            }

            if (conf.SuppressionTime is { } suppressionTimeText && SeqApiMapping.TryParseTimeSpan(suppressionTimeText, out var suppressionTime) && target.SuppressionTime != suppressionTime)
            {
                target.SuppressionTime = suppressionTime;
                changed = true;
            }

            if (conf.EventsPerSuppressionWindow is int eventsPerSuppressionWindow && target.EventsPerSuppressionWindow != eventsPerSuppressionWindow)
            {
                target.EventsPerSuppressionWindow = eventsPerSuppressionWindow;
                changed = true;
            }

            if (conf.InputSettings is { } inputSettings)
            {
                target.InputSettings ??= new InputSettingsPart();
                changed |= SeqApiMapping.ApplyToApi(target.InputSettings, inputSettings);
            }

            return changed;
        }

    }

}
