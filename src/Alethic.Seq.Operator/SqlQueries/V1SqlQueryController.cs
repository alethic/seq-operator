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
using Seq.Api.Model.Queries;

namespace Alethic.Seq.Operator.SqlQueries
{

    /// <summary>
    /// Reconciles <see cref="V1SqlQuery"/> resources with saved SQL queries in the Seq instance each one references:
    /// creates the query, shared rather than owned by the user the operator signs in as, applies the configuration to
    /// it, mirrors it in the status, and deletes it from Seq when the resource is deleted.
    /// </summary>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1SqlQuery), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1SqlQueryController :
        V1InstanceEntityController<V1SqlQuery, V1SqlQuerySpec, V1SqlQueryStatus, V1SqlQueryConf, V1SqlQueryInfo>,
        IEntityController<V1SqlQuery>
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
        public V1SqlQueryController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1SqlQueryController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "SqlQuery";

        /// <inheritdoc />
        protected override Task<bool> CanCreateFromAsync(V1Instance instance, V1SqlQuery entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.SqlQueries?.Create, cancellationToken);

        /// <inheritdoc />
        protected override async Task<V1SqlQueryInfo?> GetAsync(V1SqlQuery entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.Queries.FindAsync(id, cancellationToken));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override Task<string?> ValidateUpdateAsync(V1Instance instance, V1SqlQuery entity, V1SqlQueryConf? conf, CancellationToken cancellationToken)
        {
            return Task.FromResult(conf?.Validate());
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateCreateAsync(V1Instance instance, V1SqlQuery entity, V1SqlQueryConf? conf, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(conf?.Title))
                return "title is required to create a SQL query";

            if (string.IsNullOrWhiteSpace(conf.Sql))
                return "sql is required to create a SQL query";

            return await base.ValidateCreateAsync(instance, entity, conf, cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1SqlQuery entity, SeqConnection api, V1SqlQueryConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            // start from the server's defaults, so that whatever the spec leaves out is what Seq would choose
            var data = await api.Queries.TemplateAsync(cancellationToken);

            // shared rather than personal to whichever user the operator is signed in as
            data.OwnerId = null;

            if (conf is not null)
                ApplyToApi(data, conf);

            Logger.LogInformation("{EntityTypeName} creating SQL query in Seq.", EntityTypeName);
            var self = await api.Queries.AddAsync(data, cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully created SQL query in Seq with id: {Id}", EntityTypeName, self.Id);

            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1SqlQuery entity, SeqConnection api, string id, V1SqlQueryInfo? info, V1SqlQueryConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null)
                return;

            var data = await api.Queries.FindAsync(id, cancellationToken);
            if (ApplyToApi(data, conf))
            {
                Logger.LogInformation("{EntityTypeName} updating SQL query in Seq with id: {Id}", EntityTypeName, id);
                await api.Queries.UpdateAsync(data, cancellationToken);
                Logger.LogInformation("{EntityTypeName} successfully updated SQL query in Seq with id: {Id}", EntityTypeName, id);
            }
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} deleting SQL query from Seq with ID: {Id} (reason: Kubernetes entity deleted)", EntityTypeName, id);
            await api.Queries.RemoveAsync(await api.Queries.FindAsync(id, cancellationToken), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully deleted SQL query from Seq with ID: {Id}", EntityTypeName, id);
        }

        /// <summary>
        /// Translates a <see cref="QueryEntity"/> to a <see cref="V1SqlQueryInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static V1SqlQueryInfo ToInfo(QueryEntity source) => new V1SqlQueryInfo()
        {
            Title = source.Title,
            Description = source.Description,
            Sql = source.Sql,
            OwnerId = source.OwnerId,
            Protected = source.IsProtected,
        };

        /// <summary>
        /// Applies <paramref name="conf"/> to <paramref name="target"/>, and returns whether anything changed. Fields the
        /// configuration leaves out are left as they are.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <returns></returns>
        internal static bool ApplyToApi(QueryEntity target, V1SqlQueryConf conf)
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

            if (conf.Sql is not null && target.Sql != conf.Sql)
            {
                target.Sql = conf.Sql;
                changed = true;
            }

            if (conf.Protected is bool isProtected && target.IsProtected != isProtected)
            {
                target.IsProtected = isProtected;
                changed = true;
            }

            return changed;
        }

    }

}
