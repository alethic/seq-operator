using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Dashboards;
using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.MetricsViews;
using Alethic.Seq.Operator.Options;
using Alethic.Seq.Operator.Shared;
using Alethic.Seq.Operator.Signals;
using Alethic.Seq.Operator.SqlQueries;

using k8s.Models;

using KubeOps.Abstractions.Rbac;
using KubeOps.Abstractions.Reconciliation.Controller;
using KubeOps.KubernetesClient;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Seq.Api;
using Seq.Api.Client;
using Seq.Api.Model.Workspaces;

namespace Alethic.Seq.Operator.Workspaces
{

    /// <summary>
    /// Reconciles <see cref="V1Workspace"/> resources with workspaces in the Seq instance each one references: creates
    /// the workspace, shared rather than owned by the user the operator signs in as, applies the configuration to it,
    /// mirrors it in the status, and deletes it from Seq when the resource is deleted.
    /// </summary>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1Workspace), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Signal), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1SqlQuery), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1Dashboard), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1MetricsView), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1WorkspaceController :
        V1InstanceEntityController<V1Workspace, V1WorkspaceSpec, V1WorkspaceStatus, V1WorkspaceConf, V1WorkspaceInfo>,
        IEntityController<V1Workspace>
    {

        /// <summary>
        /// The Seq IDs of the content a configuration lists; each is <c>null</c> where the configuration leaves the list
        /// out.
        /// </summary>
        /// <param name="SignalIds"></param>
        /// <param name="SqlQueryIds"></param>
        /// <param name="DashboardIds"></param>
        /// <param name="MetricsViewIds"></param>
        internal record ResolvedContent(List<string>? SignalIds, List<string>? SqlQueryIds, List<string>? DashboardIds, List<string>? MetricsViewIds);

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
        public V1WorkspaceController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1WorkspaceController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "Workspace";

        /// <inheritdoc />
        protected override Task<bool> CanCreateFromAsync(V1Instance instance, V1Workspace entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.Workspaces?.Create, cancellationToken);

        /// <inheritdoc />
        protected override async Task<V1WorkspaceInfo?> GetAsync(V1Workspace entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.Workspaces.FindAsync(id, cancellationToken));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override Task<string?> ValidateUpdateAsync(V1Instance instance, V1Workspace entity, V1WorkspaceConf? conf, CancellationToken cancellationToken)
        {
            return Task.FromResult(conf?.Validate());
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateCreateAsync(V1Instance instance, V1Workspace entity, V1WorkspaceConf? conf, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(conf?.Title))
                return "title is required to create a workspace";

            return await base.ValidateCreateAsync(instance, entity, conf, cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1Workspace entity, SeqConnection api, V1WorkspaceConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            // start from the server's defaults, so that whatever the spec leaves out is what Seq would choose
            var data = await api.Workspaces.TemplateAsync(cancellationToken);

            // shared rather than personal to whichever user the operator is signed in as
            data.OwnerId = null;

            if (conf is not null)
            {
                var (signalIdOf, content) = await ResolveAsync(instance, entity, conf, cancellationToken);
                ApplyToApi(data, conf, signalIdOf, content);
            }

            Logger.LogInformation("{EntityTypeName} creating Workspace in Seq.", EntityTypeName);
            var self = await api.Workspaces.AddAsync(data, cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully created Workspace in Seq with id: {Id}", EntityTypeName, self.Id);

            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1Workspace entity, SeqConnection api, string id, V1WorkspaceInfo? info, V1WorkspaceConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null)
                return;

            var (signalIdOf, content) = await ResolveAsync(instance, entity, conf, cancellationToken);
            var data = await api.Workspaces.FindAsync(id, cancellationToken);
            if (ApplyToApi(data, conf, signalIdOf, content))
            {
                Logger.LogInformation("{EntityTypeName} updating Workspace in Seq with id: {Id}", EntityTypeName, id);
                await api.Workspaces.UpdateAsync(data, cancellationToken);
                Logger.LogInformation("{EntityTypeName} successfully updated Workspace in Seq with id: {Id}", EntityTypeName, id);
            }
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} deleting Workspace from Seq with ID: {Id} (reason: Kubernetes entity deleted)", EntityTypeName, id);
            await api.Workspaces.RemoveAsync(await api.Workspaces.FindAsync(id, cancellationToken), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully deleted Workspace from Seq with ID: {Id}", EntityTypeName, id);
        }

        /// <summary>
        /// Resolves the resources <paramref name="conf"/> references by name: the signals of its default signal
        /// expression, and its content.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="conf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<(Func<V1EntityReference, string> SignalIdOf, ResolvedContent? Content)> ResolveAsync(V1Instance instance, V1Workspace entity, V1WorkspaceConf conf, CancellationToken cancellationToken)
        {
            var ns = entity.Namespace();
            var signalIds = new Dictionary<(string Namespace, string Name), string>();

            foreach (var reference in conf.SignalReferences())
            {
                var key = (reference.Namespace ?? ns, reference.Name ?? "");
                if (signalIds.ContainsKey(key) == false)
                    signalIds[key] = await ResolveReferenceIdAsync<V1Signal>(instance, entity, "Signal", reference, i => i.Spec.InstanceRef, i => i.Status?.Id, cancellationToken);
            }

            string SignalIdOf(V1EntityReference reference) => reference.Id ?? signalIds[(reference.Namespace ?? ns, reference.Name ?? "")];

            if (conf.Content is not { } content)
                return (SignalIdOf, null);

            async Task<List<string>?> ResolveAllAsync<TTarget>(IList<V1EntityReference>? references, string kind, Func<TTarget, V1InstanceReference?> instanceRefOf, Func<TTarget, string?> idOf)
                where TTarget : k8s.IKubernetesObject<V1ObjectMeta>
            {
                if (references is null)
                    return null;

                var ids = new List<string>(references.Count);
                foreach (var reference in references)
                    ids.Add(await ResolveReferenceIdAsync(instance, entity, kind, reference, instanceRefOf, idOf, cancellationToken));

                return ids;
            }

            var resolved = new ResolvedContent(
                content.SignalRefs?.Select(SignalIdOf).ToList(),
                await ResolveAllAsync<V1SqlQuery>(content.SqlQueryRefs, "SqlQuery", i => i.Spec.InstanceRef, i => i.Status?.Id),
                await ResolveAllAsync<V1Dashboard>(content.DashboardRefs, "Dashboard", i => i.Spec.InstanceRef, i => i.Status?.Id),
                await ResolveAllAsync<V1MetricsView>(content.MetricsViewRefs, "MetricsView", i => i.Spec.InstanceRef, i => i.Status?.Id));

            return (SignalIdOf, resolved);
        }

        /// <summary>
        /// Translates a <see cref="WorkspaceEntity"/> to a <see cref="V1WorkspaceInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static V1WorkspaceInfo ToInfo(WorkspaceEntity source) => new V1WorkspaceInfo()
        {
            Title = source.Title,
            Description = source.Description,
            OwnerId = source.OwnerId,
            Protected = source.IsProtected,
            DefaultSignalExpression = SignalExpressions.ToInfo(source.DefaultSignalExpression),
            Content = new V1WorkspaceContentInfo()
            {
                SignalIds = source.Content?.SignalIds?.ToList() ?? [],
                SqlQueryIds = source.Content?.QueryIds?.ToList() ?? [],
                DashboardIds = source.Content?.DashboardIds?.ToList() ?? [],
                MetricsViewIds = source.Content?.ViewIds?.ToList() ?? [],
            },
        };

        /// <summary>
        /// Applies <paramref name="conf"/> to <paramref name="target"/>, and returns whether anything changed. Fields the
        /// configuration leaves out are left as they are; a content list that is set replaces the one Seq has.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <param name="signalIdOf">Gives the Seq ID of a Signal resource referenced by name.</param>
        /// <param name="content">The resolved <see cref="V1WorkspaceConf.Content"/>, if the configuration sets it.</param>
        /// <returns></returns>
        internal static bool ApplyToApi(WorkspaceEntity target, V1WorkspaceConf conf, Func<V1EntityReference, string> signalIdOf, ResolvedContent? content)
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

            if (conf.DefaultSignalExpression is { } expression)
            {
                var signal = expression.ToApi(signalIdOf);
                if (SignalExpressions.ToInfo(target.DefaultSignalExpression) != SignalExpressions.ToInfo(signal))
                {
                    target.DefaultSignalExpression = signal;
                    changed = true;
                }
            }

            if (content is not null)
            {
                target.Content ??= new WorkspaceContentPart();
                changed |= Replace(target.Content.SignalIds, content.SignalIds, i => target.Content.SignalIds = i);
                changed |= Replace(target.Content.QueryIds, content.SqlQueryIds, i => target.Content.QueryIds = i);
                changed |= Replace(target.Content.DashboardIds, content.DashboardIds, i => target.Content.DashboardIds = i);
                changed |= Replace(target.Content.ViewIds, content.MetricsViewIds, i => target.Content.ViewIds = i);
            }

            return changed;
        }

        /// <summary>
        /// Sets a list of IDs to <paramref name="desired"/> if that is given and differs from <paramref name="current"/>,
        /// and returns whether it did.
        /// </summary>
        /// <param name="current"></param>
        /// <param name="desired"></param>
        /// <param name="set"></param>
        /// <returns></returns>
        static bool Replace(List<string>? current, List<string>? desired, Action<List<string>> set)
        {
            if (desired is null || (current ?? []).SequenceEqual(desired))
                return false;

            set(desired);
            return true;
        }

    }

}
