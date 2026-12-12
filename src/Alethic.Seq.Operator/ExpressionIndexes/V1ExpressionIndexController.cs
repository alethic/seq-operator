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
using Seq.Api.Model.Indexing;

namespace Alethic.Seq.Operator.ExpressionIndexes
{

    /// <summary>
    /// Reconciles <see cref="V1ExpressionIndex"/> resources with expression indexes in the Seq instance each one
    /// references: creates the index, replaces it when the configuration changes, since Seq cannot change one, mirrors
    /// it in the status, and deletes it from Seq when the resource is deleted.
    /// </summary>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1ExpressionIndex), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1ExpressionIndexController :
        V1InstanceEntityController<V1ExpressionIndex, V1ExpressionIndexSpec, V1ExpressionIndexStatus, V1ExpressionIndexConf, V1ExpressionIndexInfo>,
        IEntityController<V1ExpressionIndex>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="kube"></param>
        /// <param name="cache"></param>
        /// <param name="lookup"></param>
        /// <param name="options"></param>
        /// <param name="logger"></param>
        public V1ExpressionIndexController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1ExpressionIndexController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "ExpressionIndex";

        /// <inheritdoc />
        protected override Task<bool> CanCreateFromAsync(V1Instance instance, V1ExpressionIndex entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.ExpressionIndexes?.Create, cancellationToken);

        /// <inheritdoc />
        protected override async Task<V1ExpressionIndexInfo?> GetAsync(V1ExpressionIndex entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.ExpressionIndexes.FindAsync(id, cancellationToken));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override Task<string?> ValidateUpdateAsync(V1Instance instance, V1ExpressionIndex entity, V1ExpressionIndexConf? conf, CancellationToken cancellationToken)
        {
            return Task.FromResult(conf is null ? "conf is required" : conf.Validate());
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1ExpressionIndex entity, SeqConnection api, V1ExpressionIndexConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null)
                throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} has no conf.");

            Logger.LogInformation("{EntityTypeName} creating expression index in Seq.", EntityTypeName);
            var self = await api.ExpressionIndexes.AddAsync(ToApi(conf, null), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully created expression index in Seq with id: {Id}", EntityTypeName, self.Id);

            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1ExpressionIndex entity, SeqConnection api, string id, V1ExpressionIndexInfo? info, V1ExpressionIndexConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null)
                return;

            var existing = await api.ExpressionIndexes.FindAsync(id, cancellationToken);
            if (NeedsReplacing(existing, conf) == false)
                return;

            // Seq refuses a second index on an expression it already indexes, so one that keeps its expression is
            // removed before it is created again; one with a new expression is created first, so that the index is
            // never missing if the new one cannot be created
            var replacement = ToApi(conf, existing);
            var sameExpression = replacement.Expression == existing.Expression;
            if (sameExpression)
            {
                Logger.LogInformation("{EntityTypeName} {Namespace}/{Name} removing expression index {Id} from Seq to recreate it with a new description.", EntityTypeName, entity.Namespace(), entity.Name(), id);
                await api.ExpressionIndexes.RemoveAsync(existing, cancellationToken);
            }

            Logger.LogInformation("{EntityTypeName} {Namespace}/{Name} creating expression index in Seq to replace {Id}.", EntityTypeName, entity.Namespace(), entity.Name(), id);
            var self = await api.ExpressionIndexes.AddAsync(replacement, cancellationToken);

            // the new ID is the only link to the new index, so record it before anything else can fail
            entity.Status.Id = self.Id;
            try
            {
                var updated = await Kube.UpdateStatusAsync(entity, cancellationToken);
                entity.Metadata.ResourceVersion = updated.Metadata.ResourceVersion;
            }
            catch (Exception e)
            {
                entity.Status.Id = id;
                await DeleteOrphanAsync(instance, entity, api, self.Id, e, cancellationToken);
                throw;
            }

            Logger.LogInformation("{EntityTypeName} {Namespace}/{Name} replaced expression index {Id} with {NewId}.", EntityTypeName, entity.Namespace(), entity.Name(), id, self.Id);

            if (sameExpression == false)
            {
                try
                {
                    await api.ExpressionIndexes.RemoveAsync(existing, cancellationToken);
                }
                catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
                {
                    // already gone
                }
                catch (Exception e)
                {
                    Logger.LogError(e, "{EntityTypeName} {Namespace}/{Name} could not remove the expression index {Id} it replaced; it is now orphaned and must be removed by hand.", EntityTypeName, entity.Namespace(), entity.Name(), id);
                }
            }
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} deleting expression index from Seq with ID: {Id} (reason: Kubernetes entity deleted)", EntityTypeName, id);
            await api.ExpressionIndexes.RemoveAsync(await api.ExpressionIndexes.FindAsync(id, cancellationToken), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully deleted expression index from Seq with ID: {Id}", EntityTypeName, id);
        }

        /// <summary>
        /// Translates an <see cref="ExpressionIndexEntity"/> to a <see cref="V1ExpressionIndexInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static V1ExpressionIndexInfo ToInfo(ExpressionIndexEntity source) => new V1ExpressionIndexInfo()
        {
            Expression = source.Expression,
            Description = source.Description,
        };

        /// <summary>
        /// Returns whether <paramref name="existing"/> differs from what <paramref name="conf"/> asks for, and so has to
        /// be replaced. A description the configuration leaves out is not compared.
        /// </summary>
        /// <param name="existing"></param>
        /// <param name="conf"></param>
        /// <returns></returns>
        internal static bool NeedsReplacing(ExpressionIndexEntity existing, V1ExpressionIndexConf conf)
        {
            if (conf.Expression is not null && existing.Expression != conf.Expression)
                return true;

            if (conf.Description is not null && (existing.Description ?? "") != conf.Description)
                return true;

            return false;
        }

        /// <summary>
        /// Builds the expression index <paramref name="conf"/> asks for. A description it leaves out is that of
        /// <paramref name="existing"/>, if there is one, and Seq's own otherwise.
        /// </summary>
        /// <param name="conf"></param>
        /// <param name="existing"></param>
        /// <returns></returns>
        internal static ExpressionIndexEntity ToApi(V1ExpressionIndexConf conf, ExpressionIndexEntity? existing) => new ExpressionIndexEntity()
        {
            Expression = conf.Expression ?? existing?.Expression,
            Description = conf.Description ?? existing?.Description,
        };

    }

}
