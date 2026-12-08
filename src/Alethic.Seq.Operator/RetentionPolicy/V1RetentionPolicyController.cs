using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Options;

using k8s.Models;

using KubeOps.Abstractions.Rbac;
using KubeOps.Abstractions.Reconciliation.Controller;
using KubeOps.KubernetesClient;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Seq.Api;
using Seq.Api.Client;
using Seq.Api.Model.Retention;

namespace Alethic.Seq.Operator.RetentionPolicy
{

    /// <summary>
    /// Reconciles <see cref="V1RetentionPolicy"/> resources with retention policies in the Seq instance each one
    /// references: creates the policy, applies the configuration to it, mirrors it in the status, and deletes it from
    /// Seq when the resource is deleted.
    /// </summary>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1RetentionPolicy), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1RetentionPolicyController :
        V1InstanceEntityController<V1RetentionPolicy, V1RetentionPolicySpec, V1RetentionPolicyStatus, V1RetentionPolicyConf, V1RetentionPolicyInfo>,
        IEntityController<V1RetentionPolicy>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="kube"></param>
        /// <param name="cache"></param>
        /// <param name="lookup"></param>
        /// <param name="options"></param>
        /// <param name="logger"></param>
        public V1RetentionPolicyController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1RetentionPolicyController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "RetentionPolicy";

        /// <inheritdoc />
        protected override Task<bool> CanAttachFromAsync(V1Instance instance, V1RetentionPolicy entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.RetentionPolicies?.Attach, cancellationToken);

        /// <inheritdoc />
        protected override Task<bool> CanCreateFromAsync(V1Instance instance, V1RetentionPolicy entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.RetentionPolicies?.Create, cancellationToken);

        /// <inheritdoc />
        protected override async Task<V1RetentionPolicyInfo?> GetAsync(V1RetentionPolicy entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.RetentionPolicies.FindAsync(id, cancellationToken));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateUpdateAsync(V1Instance instance, V1RetentionPolicy entity, V1RetentionPolicyConf? conf, CancellationToken cancellationToken)
        {
            return null;
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1RetentionPolicy entity, SeqConnection api, V1RetentionPolicyConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} creating RetentionPolicy in Seq.", EntityTypeName);
            var data = new RetentionPolicyEntity();
            ApplyToApi(data, conf);
            var self = await api.RetentionPolicies.AddAsync(data, cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully created RetentionPolicy in Seq with id: {Id}", EntityTypeName, self.Id);
            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1RetentionPolicy entity, SeqConnection api, string id, V1RetentionPolicyInfo? info, V1RetentionPolicyConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            var data = await api.RetentionPolicies.FindAsync(id, cancellationToken);
            if (ApplyToApi(data, conf) == false)
            {
                Logger.LogDebug("{EntityTypeName} RetentionPolicy {Id} in Seq is unchanged.", EntityTypeName, id);
                return;
            }

            Logger.LogInformation("{EntityTypeName} updating RetentionPolicy in Seq with id: {Id}", EntityTypeName, id);
            await api.RetentionPolicies.UpdateAsync(data, cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully updated RetentionPolicy in Seq with id: {Id}", EntityTypeName, id);
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} deleting RetentionPolicy from Seq with ID: {Id} (reason: Kubernetes entity deleted)", EntityTypeName, id);
            await api.RetentionPolicies.RemoveAsync(await api.RetentionPolicies.FindAsync(id, cancellationToken), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully deleted RetentionPolicy from Seq with ID: {Id}", EntityTypeName, id);
        }

        /// <summary>
        /// Translates a <see cref="RetentionPolicyEntity"/> to a <see cref="V1RetentionPolicyInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        V1RetentionPolicyInfo ToInfo(RetentionPolicyEntity source)
        {
            return new V1RetentionPolicyInfo()
            {
                RetentionTime = source.RetentionTime.ToString(),
            };
        }

        /// <summary>
        /// Applies the configuration to a <see cref="RetentionPolicyEntity"/> for creating or updating, and returns
        /// whether that changes it.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <returns></returns>
        internal static bool ApplyToApi(RetentionPolicyEntity target, V1RetentionPolicyConf? conf)
        {
            if (conf?.RetentionTime is string retentionTimeText && TimeSpan.Parse(retentionTimeText) is var retentionTime && target.RetentionTime != retentionTime)
            {
                target.RetentionTime = retentionTime;
                return true;
            }

            return false;
        }

    }

}
