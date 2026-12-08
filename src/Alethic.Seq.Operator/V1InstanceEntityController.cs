using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Options;
using Alethic.Seq.Operator.Shared;
using Alethic.Seq.Operator.Signals;

using k8s;
using k8s.Models;

using KubeOps.Abstractions.Reconciliation;
using KubeOps.KubernetesClient;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Seq.Api;
using Seq.Api.Client;
using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator
{

    /// <summary>
    /// Base of the controllers of resources that each stand for an object in a Seq instance, such as Signals and
    /// Alerts. Finds or creates the object in the Instance the resource references, as the Instance's permissions
    /// allow, applies the resource's configuration to it, and deletes it from Seq when the resource is deleted.
    /// </summary>
    /// <typeparam name="TEntity">The resource type.</typeparam>
    /// <typeparam name="TSpec">The type of the resource's spec.</typeparam>
    /// <typeparam name="TStatus">The type of the resource's status.</typeparam>
    /// <typeparam name="TConf">The type of the configuration in the spec that is applied to Seq.</typeparam>
    /// <typeparam name="TInfo">The type of the information read back from Seq and shown in status.</typeparam>
    public abstract class V1InstanceEntityController<TEntity, TSpec, TStatus, TConf, TInfo> :
        V1Controller<TEntity, TSpec, TStatus, TConf, TInfo>
        where TEntity : IKubernetesObject<V1ObjectMeta>, V1InstanceEntity<TSpec, TStatus, TConf, TInfo>
        where TSpec : V1InstanceEntitySpec<TConf>
        where TStatus : V1InstanceEntityStatus<TInfo>
        where TConf : class
        where TInfo : class
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="kube"></param>
        /// <param name="cache"></param>
        /// <param name="lookup"></param>
        /// <param name="options"></param>
        /// <param name="logger"></param>
        public V1InstanceEntityController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <summary>
        /// Returns <c>true</c> if the given entity can attach to existing Seq objects in the given instance. Only asked
        /// when <see cref="FindAsync"/> finds one; a kind that never adopts an existing object keeps this default, which
        /// permits nothing.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected virtual Task<bool> CanAttachFromAsync(V1Instance instance, TEntity entity, CancellationToken cancellationToken)
        {
            return Task.FromResult(false);
        }

        /// <summary>
        /// Returns <c>true</c> if the given entity can create new Seq objects in the given instance.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected abstract Task<bool> CanCreateFromAsync(V1Instance instance, TEntity entity, CancellationToken cancellationToken);

        /// <summary>
        /// Returns <c>true</c> if the namespace of the given entity may still use the object it is linked to in the given
        /// instance: if it may create objects there, or attach to existing ones.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<bool> IsPermittedAsync(V1Instance instance, TEntity entity, CancellationToken cancellationToken)
        {
            return await CanCreateFromAsync(instance, entity, cancellationToken) || await CanAttachFromAsync(instance, entity, cancellationToken);
        }

        /// <summary>
        /// Returns the identity of the Seq server <paramref name="instance"/> reaches, as recorded in a resource's
        /// <c>status.server</c>: the endpoint of a remote Instance, or the namespace and name of a deployed one. A
        /// deployed Instance deleted and created again under the same name keeps its data volume, and so its Seq and the
        /// IDs in it; a remote one is the server at its endpoint, whatever Instance object points there.
        /// </summary>
        /// <param name="instance"></param>
        /// <returns></returns>
        internal static string ServerOf(V1Instance instance)
        {
            if (instance.Spec.Remote is { } remote)
            {
                var endpoint = remote.Endpoint?.Trim() ?? "";
                if (Uri.TryCreate(endpoint, UriKind.Absolute, out var uri))
                    endpoint = uri.GetLeftPart(UriPartial.Path).ToLowerInvariant();

                return "remote " + endpoint.TrimEnd('/');
            }

            return $"deployed {instance.Namespace()}/{instance.Name()}";
        }

        /// <summary>
        /// Returns whether an object recorded as held by <paramref name="recorded"/> may be used through an Instance that
        /// reaches <paramref name="current"/>. A resource with nothing recorded predates the record, and is taken to be
        /// in the server its Instance reaches now.
        /// </summary>
        /// <param name="recorded">The server recorded in the resource's status.</param>
        /// <param name="current">The server the Instance the resource references reaches now.</param>
        /// <returns></returns>
        internal static bool IsSameServer(string? recorded, string current)
        {
            return string.IsNullOrEmpty(recorded) || recorded == current;
        }

        /// <summary>
        /// Gets the <typeparamref name="TInfo"/> for the entity with the given <paramref name="id"/> or returns <c>null</c>.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="api"></param>
        /// <param name="id"></param>
        /// <param name="defaultNamespace"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected abstract Task<TInfo?> GetAsync(TEntity entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken);

        /// <summary>
        /// Attempts to locate an existing matching entity, or returns <c>null</c>.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="api"></param>
        /// <param name="spec"></param>
        /// <param name="defaultNamespace"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected virtual Task<string?> FindAsync(TEntity entity, SeqConnection api, TSpec spec, string defaultNamespace, CancellationToken cancellationToken)
        {
            return Task.FromResult<string?>(null);
        }

        /// <summary>
        /// Performs a validation on the <paramref name="conf"/> parameter for usage in create operations.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="conf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected virtual async Task<string?> ValidateCreateAsync(V1Instance instance, TEntity entity, TConf? conf, CancellationToken cancellationToken)
        {
            return await ValidateUpdateAsync(instance, entity, conf, cancellationToken);
        }

        /// <summary>
        /// Performs a validation on the <paramref name="conf"/> parameter for usage in update operations.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="conf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected abstract Task<string?> ValidateUpdateAsync(V1Instance instance, TEntity entity, TConf? conf, CancellationToken cancellationToken);

        /// <summary>
        /// Attempts to perform a creation through the API. If successful returns the new ID value.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="api"></param>
        /// <param name="conf"></param>
        /// <param name="defaultNamespace"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected abstract Task<string> CreateAsync(V1Instance instance, TEntity entity, SeqConnection api, TConf? conf, string defaultNamespace, CancellationToken cancellationToken);

        /// <summary>
        /// Attempts to perform an update through the API.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="api"></param>
        /// <param name="id"></param>
        /// <param name="info"></param>
        /// <param name="conf"></param>
        /// <param name="defaultNamespace"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected abstract Task UpdateAsync(V1Instance instance, TEntity entity, SeqConnection api, string id, TInfo? info, TConf? conf, string defaultNamespace, CancellationToken cancellationToken);

        /// <summary>
        /// Removes an object just created in Seq whose ID could not be recorded, so that the retry does not leave it
        /// behind as a duplicate. Failure to remove it is logged and swallowed, so the original error is what surfaces.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="api"></param>
        /// <param name="id"></param>
        /// <param name="cause"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected async Task DeleteOrphanAsync(V1Instance instance, TEntity entity, SeqConnection api, string id, Exception cause, CancellationToken cancellationToken)
        {
            Logger.LogWarning(cause, "{EntityTypeName} {Namespace}/{Name} created {Id} in Seq but could not record it; removing it so the retry does not create a duplicate.", EntityTypeName, entity.Namespace(), entity.Name(), id);

            try
            {
                await DeleteAsync(instance, api, id, cancellationToken);
            }
            catch (Exception e)
            {
                Logger.LogError(e, "{EntityTypeName} {Namespace}/{Name} could not remove {Id} from Seq; it is now orphaned and must be removed by hand.", EntityTypeName, entity.Namespace(), entity.Name(), id);
            }
        }

        /// <summary>
        /// Resolves a reference to the ID of the object in Seq: the ID it gives, or that of the object the resource it
        /// names created in Seq. The resource must belong to the same Seq instance; one that does not exist, or has not
        /// been created in Seq yet, is retried.
        /// </summary>
        /// <typeparam name="TTarget"></typeparam>
        /// <param name="instance">The Seq instance of <paramref name="entity"/>.</param>
        /// <param name="entity">The resource holding the reference.</param>
        /// <param name="kind">The kind of the referenced resource, for messages.</param>
        /// <param name="reference">The reference, valid by <see cref="V1EntityReference.Validate"/>.</param>
        /// <param name="instanceRefOf">Gives the Seq instance of the referenced resource.</param>
        /// <param name="idOf">Gives the Seq ID of the referenced resource.</param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected async Task<string> ResolveReferenceIdAsync<TTarget>(V1Instance instance, TEntity entity, string kind, V1EntityReference reference, Func<TTarget, V1InstanceReference?> instanceRefOf, Func<TTarget, string?> idOf, CancellationToken cancellationToken)
            where TTarget : IKubernetesObject<V1ObjectMeta>
        {
            if (reference.Id is { Length: > 0 } referenceId)
                return referenceId;

            if (string.IsNullOrWhiteSpace(reference.Name))
                throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: a {kind} reference has no name.");

            var ns = reference.Namespace ?? entity.Namespace();

            // read past the lookup cache: the ID appears in the status of the resource only once it has been created in Seq
            var target = await Kube.GetAsync<TTarget>(reference.Name, ns, cancellationToken: cancellationToken);
            if (target is null)
                throw new RetryException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} references {kind} {ns}/{reference.Name}, which does not exist.");

            // an ID means nothing to any other Seq server
            var targetInstanceRef = instanceRefOf(target);
            var targetInstanceName = targetInstanceRef?.Name;
            var targetInstanceNamespace = targetInstanceRef?.Namespace ?? target.Namespace();
            if (targetInstanceName != instance.Name() || targetInstanceNamespace != instance.Namespace())
                throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: {kind} {ns}/{reference.Name} belongs to Seq instance {targetInstanceNamespace}/{targetInstanceName}, not {instance.Namespace()}/{instance.Name()}.");

            if (idOf(target) is not { Length: > 0 } id)
                throw new RetryException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} references {kind} {ns}/{reference.Name}, which has not been created in Seq yet.");

            return id;
        }

        /// <summary>
        /// Resolves the Signal resources a signal expression references, and builds the expression Seq uses, or
        /// <c>null</c> for no signals.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="expression"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected async Task<SignalExpressionPart?> ResolveSignalExpressionAsync(V1Instance instance, TEntity entity, V1SignalExpression expression, CancellationToken cancellationToken)
        {
            var ids = new Dictionary<(string Namespace, string Name), string>();

            foreach (var reference in expression.References())
            {
                var key = (reference.Namespace ?? entity.Namespace(), reference.Name ?? "");
                if (ids.ContainsKey(key) == false)
                    ids[key] = await ResolveReferenceIdAsync<V1Signal>(instance, entity, "Signal", reference, i => i.Spec.InstanceRef, i => i.Status?.Id, cancellationToken);
            }

            return expression.ToApi(reference => ids[(reference.Namespace ?? entity.Namespace(), reference.Name ?? "")]);
        }

        /// <summary>
        /// Resolves the values of app settings, reading those from Secrets in the namespace of the resource.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="settings"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected async Task<ResolvedAppSettings> ResolveSettingsAsync(TEntity entity, IEnumerable<V1AppSetting> settings, CancellationToken cancellationToken)
        {
            var values = new Dictionary<string, string?>();
            var fromSecrets = new HashSet<string>();
            var lines = new List<string>();

            foreach (var setting in settings)
            {
                if (setting.Name is not { } name)
                    continue;

                if (setting.ValueFrom?.SecretKeyRef is { } secretKeyRef)
                {
                    var (value, resourceVersion) = await Lookup.ResolveSecretKeyAsync(secretKeyRef, entity.Namespace(), cancellationToken);
                    values[name] = value;
                    fromSecrets.Add(name);
                    lines.Add($"{name}<-{secretKeyRef.Name}/{secretKeyRef.Key}@{resourceVersion}");
                }
                else
                {
                    values[name] = setting.Value;
                    lines.Add($"{name}={setting.Value}");
                }
            }

            lines.Sort(StringComparer.Ordinal);
            return new ResolvedAppSettings(values, fromSecrets, AppSettingValues.Hash(lines));
        }

        /// <inheritdoc />
        protected override async Task<TEntity> Reconcile(TEntity entity, CancellationToken cancellationToken)
        {
            if (entity.Spec.InstanceRef is null)
                throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} missing a Seq instance reference.");

            var instance = await Lookup.ResolveInstanceRefAsync(entity.Spec.InstanceRef, entity.Namespace(), cancellationToken);
            if (instance is null)
                throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} could not resolve Seq instance.");

            // a resource the Instance made for the Seq it deployed, such as its own ApiKey, is removed by the Instance once
            // it is remote; made again on the remote server in the meantime, it would be left there
            if (instance.Spec.Remote is not null && entity.IsOwnedByEntity(instance))
            {
                Logger.LogDebug("{EntityTypeName} {Namespace}/{Name} belongs to the deployment of Instance {InstanceNamespace}/{InstanceName}, which is now remote, skipping.", EntityTypeName, entity.Namespace(), entity.Name(), instance.Namespace(), instance.Name());
                return entity;
            }

            var api = await GetInstanceConnectionAsync(instance, cancellationToken);
            if (api is null)
                throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} failed to retrieve API client.");

            try
            {
                // an object already linked must still be in this Instance, and the namespace must still be allowed to
                // use it: the ID is otherwise used to update, and in the end delete, whatever object it names
                var server = ServerOf(instance);
                if (string.IsNullOrWhiteSpace(entity.Status.Id) == false)
                {
                    if (IsSameServer(entity.Status.Server, server) == false)
                    {
                        // the Instance now reaches another Seq server (spec.instanceRef names another Instance, or the
                        // Instance moved between deployed and remote, or to another endpoint): the ID names nothing,
                        // or something else, there, so the object is created or adopted there afresh, and the one on
                        // the old server is left where it is
                        Logger.LogWarning("{EntityTypeName} {Namespace}/{Name} was linked to {Id} on Seq server {RecordedServer}, but its Instance now reaches {Server}: linking it to an object there instead (the original is left on the old server).", EntityTypeName, entity.Namespace(), entity.Name(), entity.Status.Id, entity.Status.Server, server);
                        entity.Status.Id = null;
                        entity.Status.Server = null;
                        entity.Status.Info = null;
                        entity = await Kube.UpdateStatusAsync(entity, cancellationToken);
                    }
                    else
                    {
                        if (await IsPermittedAsync(instance, entity, cancellationToken) == false)
                            throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: referenced Seq instance does not permit creating from this namespace.");

                        // earlier releases did not record the server; take the one the ID has been used with until now
                        if (string.IsNullOrEmpty(entity.Status.Server))
                            entity.Status.Server = server;
                    }
                }

                // we have not resolved a remote entity
                if (string.IsNullOrWhiteSpace(entity.Status.Id))
                {
                    Logger.LogDebug("{EntityTypeName} {Namespace}/{Name} has not yet been reconciled, checking if entity exists in Seq.", EntityTypeName, entity.Namespace(), entity.Name());

                    // find existing remote entity
                    var entityId = await FindAsync(entity, api, entity.Spec, entity.Namespace(), cancellationToken);
                    if (entityId is null)
                    {
                        Logger.LogInformation("{EntityTypeName} {Namespace}/{Name} could not be located, creating.", EntityTypeName, entity.Namespace(), entity.Name());

                        if (await CanCreateFromAsync(instance, entity, cancellationToken) == false)
                            throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: referenced Seq instance does not permit creating from this namespace.");

                        // validate configuration version used for initialization
                        if (await ValidateCreateAsync(instance, entity, entity.Spec.Conf, cancellationToken) is string msg)
                            throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: {msg}");

                        // create new entity and associate
                        var id = await CreateAsync(instance, entity, api, entity.Spec.Conf, entity.Namespace(), cancellationToken);
                        Logger.LogInformation("{EntityTypeName} {Namespace}/{Name} created with {Id}", EntityTypeName, entity.Namespace(), entity.Name(), id);

                        // the ID is the only link to what was just created, and most kinds cannot be found again without it,
                        // so save it now; if that fails, remove the object rather than let the retry create a second one
                        entity.Status.Id = id;
                        entity.Status.Server = server;
                        try
                        {
                            entity = await Kube.UpdateStatusAsync(entity, cancellationToken);
                        }
                        catch (Exception e)
                        {
                            await DeleteOrphanAsync(instance, entity, api, id, e, cancellationToken);
                            throw;
                        }
                    }
                    else
                    {
                        if (await CanAttachFromAsync(instance, entity, cancellationToken) == false)
                            throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: referenced Seq instance does not permit attaching from this namespace.");

                        entity.Status.Id = entityId;
                        entity.Status.Server = server;
                        Logger.LogInformation("{EntityTypeName} {Namespace}/{Name} found with {Id}", EntityTypeName, entity.Namespace(), entity.Name(), entity.Status.Id);

                        // save the status
                        entity = await Kube.UpdateStatusAsync(entity, cancellationToken);
                    }
                }

                // at this point we must have a reference to an entity
                if (string.IsNullOrWhiteSpace(entity.Status.Id))
                    throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is missing an existing ID.");

                // attempt to retrieve existing entity
                Logger.LogDebug("{EntityTypeName} {Namespace}/{Name} checking if entity exists in Seq with ID {Id}", EntityTypeName, entity.Namespace(), entity.Name(), entity.Status.Id);
                var info = await GetAsync(entity, api, entity.Status.Id, entity.Namespace(), cancellationToken);
                if (info is null)
                {
                    // no matching remote entity that correlates directly with ID, reset and retry to go back to Find/Create
                    Logger.LogInformation("{EntityTypeName} {Namespace}/{Name} not found in Seq, clearing status and scheduling recreation", EntityTypeName, entity.Namespace(), entity.Name());
                    entity.Status.Id = null;
                    entity.Status.Server = null;
                    entity.Status.Info = null;
                    entity = await Kube.UpdateStatusAsync(entity, cancellationToken);
                    throw new RetryException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} has missing API object, invalidating.");
                }

                // apply configuration if specified
                if (entity.Spec.Conf is { } conf)
                {
                    if (await ValidateUpdateAsync(instance, entity, conf, cancellationToken) is string msg)
                        throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: {msg}");

                    await UpdateAsync(instance, entity, api, entity.Status.Id, info, conf, entity.Namespace(), cancellationToken);

                    // read it again, so the status shows what the update left in Seq rather than what was there before
                    info = await GetAsync(entity, api, entity.Status.Id, entity.Namespace(), cancellationToken) ?? info;
                }

                // save entity
                await ApplyStatusAsync(entity, api, info, entity.Namespace(), cancellationToken);
                entity = await Kube.UpdateStatusAsync(entity, cancellationToken);
                return entity;
            }
            catch (SeqApiException e)
            {
                EvictIfRejected(instance, api, e);
                throw;
            }
        }

        /// <summary>
        /// Applies any modification to the entity status just before saving it.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="api"></param>
        /// <param name="info"></param>
        /// <param name="defaultNamespace"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected virtual Task ApplyStatusAsync(TEntity entity, SeqConnection api, TInfo? info, string defaultNamespace, CancellationToken cancellationToken)
        {
            entity.Status.Info = info;
            return Task.CompletedTask;
        }

        /// <summary>
        /// Implement this method to delete a specific entity from the API.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="api"></param>
        /// <param name="id"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected abstract Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken);

        /// <inheritdoc />
        public override sealed async Task<ReconciliationResult<TEntity>> DeletedAsync(TEntity entity, CancellationToken cancellationToken)
        {
            // whether the Instance is itself being deleted, in which case removing the object from Seq is best effort
            var instanceDeleting = false;

            try
            {
                if (string.IsNullOrWhiteSpace(entity.Status.Id))
                {
                    Logger.LogWarning("{EntityTypeName} {EntityNamespace}/{EntityName} has no known ID, skipping delete (reason: entity was never successfully created in Seq).", EntityTypeName, entity.Namespace(), entity.Name());
                    return ReconciliationResult<TEntity>.Success(entity);
                }

                if (entity.Spec.InstanceRef is not { Name: { } instanceName } instanceRef)
                {
                    Logger.LogWarning("{EntityTypeName} {EntityNamespace}/{EntityName} has no Seq instance reference, skipping delete of {Id}.", EntityTypeName, entity.Namespace(), entity.Name(), entity.Status.Id);
                    return ReconciliationResult<TEntity>.Success(entity);
                }

                // read past the lookup cache: a cached Instance may already be gone, or not yet show it is being deleted
                var instance = await Kube.GetAsync<V1Instance>(instanceName, instanceRef.Namespace ?? entity.Namespace(), cancellationToken: cancellationToken);
                if (instance is null)
                {
                    // without the Instance there are no credentials to reach Seq with; holding the finalizer would
                    // only block the delete (and any namespace containing it) forever
                    Logger.LogWarning("{EntityTypeName} {EntityNamespace}/{EntityName} references Seq instance {InstanceName} which no longer exists, skipping delete of {Id} (it is left in Seq).", EntityTypeName, entity.Namespace(), entity.Name(), instanceName, entity.Status.Id);
                    return ReconciliationResult<TEntity>.Success(entity);
                }

                instanceDeleting = instance.Metadata.DeletionTimestamp is not null;

                // an ID means nothing to any other Seq server: deleting by it would remove some other object
                if (IsSameServer(entity.Status.Server, ServerOf(instance)) == false)
                {
                    Logger.LogWarning("{EntityTypeName} {EntityNamespace}/{EntityName} was linked to {Id} on Seq server {RecordedServer}, but its Instance {InstanceNamespace}/{InstanceName} now reaches {Server}, skipping delete (it is left on the original server).", EntityTypeName, entity.Namespace(), entity.Name(), entity.Status.Id, entity.Status.Server, instance.Namespace(), instance.Name(), ServerOf(instance));
                    return ReconciliationResult<TEntity>.Success(entity);
                }

                // the namespace must still be allowed to use the Instance; otherwise the ID is not its to delete
                if (await IsPermittedAsync(instance, entity, cancellationToken) == false)
                {
                    Logger.LogWarning("{EntityTypeName} {EntityNamespace}/{EntityName} references Seq instance {InstanceNamespace}/{InstanceName}, which no longer permits creating from or attaching from this namespace, skipping delete of {Id} (it is left in Seq).", EntityTypeName, entity.Namespace(), entity.Name(), instance.Namespace(), instance.Name(), entity.Status.Id);
                    return ReconciliationResult<TEntity>.Success(entity);
                }

                var api = await GetInstanceConnectionAsync(instance, cancellationToken);
                if (api is null)
                    throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} failed to retrieve API client.");

                try
                {
                    var self = await GetAsync(entity, api, entity.Status.Id, entity.Namespace(), cancellationToken);
                    if (self is null)
                    {
                        Logger.LogWarning("{EntityTypeName} {EntityNamespace}/{EntityName} with ID {Id} not found in Seq, skipping delete (reason: already deleted externally).", EntityTypeName, entity.Namespace(), entity.Name(), entity.Status.Id);
                        return ReconciliationResult<TEntity>.Success(entity);
                    }

                    Logger.LogInformation("{EntityTypeName} {Namespace}/{Name} initiating deletion from Seq with ID: {Id} (reason: Kubernetes entity was deleted)", EntityTypeName, entity.Namespace(), entity.Name(), entity.Status.Id);
                    await DeleteAsync(instance, api, entity.Status.Id, cancellationToken);
                    Logger.LogInformation("{EntityTypeName} {Namespace}/{Name} deletion completed successfully", EntityTypeName, entity.Namespace(), entity.Name());
                    return ReconciliationResult<TEntity>.Success(entity);
                }
                catch (SeqApiException e)
                {
                    EvictIfRejected(instance, api, e);
                    throw;
                }
            }
            catch (Exception e) when (instanceDeleting)
            {
                // the Instance is going too, and a deployed one takes its Seq server with it; an unreachable Seq is no
                // reason to hold this entity, or the namespace both are in, in Terminating
                Logger.LogWarning(e, "{EntityTypeName} {EntityNamespace}/{EntityName} could not remove {Id} from Seq while its Seq instance is being deleted, skipping delete (it is left in Seq).", EntityTypeName, entity.Namespace(), entity.Name(), entity.Status.Id);
                return ReconciliationResult<TEntity>.Success(entity);
            }
            catch (RetryException e)
            {
                Logger.LogError("Retry hit deleting {EntityTypeName} {EntityNamespace}/{EntityName}: {Message}", EntityTypeName, entity.Namespace(), entity.Name(), e.Message);
                return await RetryAfterFailureAsync(entity, "Deleting", "Retry", e, cancellationToken);
            }
            catch (Exception e)
            {
                // returned rather than thrown, so the delete is retried for as long as it fails rather than dropped
                Logger.LogError(e, "Unexpected exception deleting {EntityTypeName} {EntityNamespace}/{EntityName}.", EntityTypeName, entity.Namespace(), entity.Name());
                return await RetryAfterFailureAsync(entity, "Deleting", "Unknown", e, cancellationToken);
            }
        }

    }

}
