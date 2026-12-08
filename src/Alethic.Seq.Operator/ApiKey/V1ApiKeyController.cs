using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.AppInstances;
using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Options;
using Alethic.Seq.Operator.Shared;

using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Rbac;
using KubeOps.Abstractions.Reconciliation.Controller;
using KubeOps.KubernetesClient;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Seq.Api;
using Seq.Api.Client;
using Seq.Api.Model.Inputs;
using Seq.Api.Model.LogEvents;
using Seq.Api.Model.Security;
using Seq.Api.Model.Shared;

namespace Alethic.Seq.Operator.ApiKey
{

    /// <summary>
    /// Reconciles <see cref="V1ApiKey"/> resources with API keys in the Seq instance each one references: creates the
    /// key, with the token from the referenced secret if it holds one, or adopts the one with the title the operator
    /// generates, applies the configuration to it, writes the Seq endpoint and the token to a secret, mirrors the key
    /// in the status, and deletes it from Seq when the resource is deleted.
    /// </summary>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1ApiKey), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1ApiKeyController :
        V1InstanceEntityController<V1ApiKey, V1ApiKeySpec, V1ApiKeyStatus, V1ApiKeyConf, V1ApiKeyInfo>,
        IEntityController<V1ApiKey>
    {

        /// <summary>
        /// Returns <paramref name="value"/>, or <c>null</c> if it is empty or whitespace.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

        /// <summary>
        /// The key in the API key's secret that holds the URL of the Seq server.
        /// </summary>
        const string SECRET_ENDPOINT_KEY_NAME = "endpoint";
        /// <summary>
        /// The key in the API key's secret that holds the token. A token already there when the key is created is given
        /// to Seq instead of one Seq generates.
        /// </summary>
        const string SECRET_TOKEN_KEY_NAME = "token";

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="kube"></param>
        /// <param name="cache"></param>
        /// <param name="lookup"></param>
        /// <param name="options"></param>
        /// <param name="logger"></param>
        public V1ApiKeyController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1ApiKeyController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "ApiKey";

        /// <summary>
        /// Returns <c>true</c> if this ApiKey is the deployment token which has automatic permissions. This token has all permissions always.
        /// </summary>
        /// <returns></returns>
        bool IsDeploymentToken(V1Instance instance, V1ApiKey entity)
        {
            // remote instance can never have an admin token
            if (instance.Spec.Remote is not null)
                return false;

            // match to the ApiKey the Instance controller creates for itself, which is always in the Instance's namespace
            return entity.Namespace() == instance.Namespace() && entity.Name() == instance.Name() + "-operator";
        }

        /// <summary>
        /// Returns whether the given <see cref="V1InstanceApiKeyPermissions"/> allow an ApiKey to be assigned the specified
        /// Seq permission, or <c>null</c> if they do not say.
        /// </summary>
        /// <param name="permissions"></param>
        /// <param name="permission"></param>
        /// <returns></returns>
        internal static bool? IsPermissionGranted(V1InstanceApiKeyPermissions? permissions, V1ApiKeyPermission permission) => permission switch
        {
            V1ApiKeyPermission.Public => permissions?.SetPublic,
            V1ApiKeyPermission.Ingest => permissions?.SetIngest,
            V1ApiKeyPermission.Read => permissions?.SetRead,
            V1ApiKeyPermission.Write => permissions?.SetWrite,
            V1ApiKeyPermission.Project => permissions?.SetProject,
            V1ApiKeyPermission.System => permissions?.SetSystem,
            V1ApiKeyPermission.Organization => permissions?.SetOrganization,
#pragma warning disable CS0618
            // Setup was split into Project and System, so it requires both
            V1ApiKeyPermission.Setup => permissions?.SetProject is true && permissions?.SetSystem is true,
#pragma warning restore CS0618
            _ => false,
        };

        /// <summary>
        /// Returns whether a Seq permission may be assigned when the Instance's permissions do not say. Public and Ingest
        /// only allow sending events, so they are allowed unless denied; anything that reads or changes Seq must be granted.
        /// </summary>
        /// <param name="permission"></param>
        /// <returns></returns>
        internal static bool IsPermissionGrantedByDefault(V1ApiKeyPermission permission) => permission is V1ApiKeyPermission.Public or V1ApiKeyPermission.Ingest;

        /// <summary>
        /// Returns the Seq permissions in <paramref name="permissions"/> that the Instance does not permit an ApiKey in the
        /// specified namespace to assign.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="ns"></param>
        /// <param name="permissions"></param>
        /// <returns></returns>
        internal static List<V1ApiKeyPermission> GetDeniedPermissions(V1Instance instance, V1Namespace ns, IEnumerable<V1ApiKeyPermission> permissions)
        {
            return permissions
                .Distinct()
                .Where(permission => instance.CheckPermission(ns, IsPermissionGrantedByDefault(permission), p => IsPermissionGranted(p.ApiKeys, permission)) == false)
                .ToList();
        }

        /// <inheritdoc />
        protected override async Task<bool> CanAttachFromAsync(V1Instance instance, V1ApiKey entity, CancellationToken cancellationToken)
        {
            return IsDeploymentToken(instance, entity) || await instance.CheckPermissionAsync(Lookup, entity, false, p => p.ApiKeys?.Attach, cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task<bool> CanCreateFromAsync(V1Instance instance, V1ApiKey entity, CancellationToken cancellationToken)
        {
            return IsDeploymentToken(instance, entity) || await instance.CheckPermissionAsync(Lookup, entity, false, p => p.ApiKeys?.Create, cancellationToken);
        }

        /// <summary>
        /// Returns <c>true</c> if this ApiKey can set the title.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<bool> CanSetTitleAsync(V1Instance instance, V1ApiKey entity, CancellationToken cancellationToken)
        {
            return IsDeploymentToken(instance, entity) || await instance.CheckPermissionAsync(Lookup, entity, false, p => p.ApiKeys?.SetTitle, cancellationToken);
        }

        /// <summary>
        /// Searches for an existing entity by title.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="api"></param>
        /// <param name="title"></param>
        /// <param name="defaultNamespace"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<string?> FindByTitleAsync(V1ApiKey entity, SeqConnection api, string title, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                var apiKeys = (IEnumerable<ApiKeyEntity>)await api.ApiKeys.ListAsync(null, shared: true, cancellationToken: cancellationToken);
                var apiKey = apiKeys.FirstOrDefault(i => i.Title == title);
                if (apiKey is null)
                {
                    Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} could not find ApiKey with title {Title}.", EntityTypeName, entity.Namespace(), entity.Name(), title);
                    return null;
                }

                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} found existing ApiKey: {Id}", EntityTypeName, entity.Namespace(), entity.Name(), apiKey.Id);
                return apiKey.Id;
            }
            catch (SeqApiException e)
            {
                Logger.LogInformation(e, "{EntityTypeName} {EntityNamespace}/{EntityName} exception finding ApiKey.", EntityTypeName, entity.Namespace(), entity.Name());
                return null;
            }
        }

        /// <inheritdoc />
        protected override async Task<string?> FindAsync(V1ApiKey entity, SeqConnection api, V1ApiKeySpec spec, string defaultNamespace, CancellationToken cancellationToken)
        {
            // no manually specified title
            // this would result in an auto generated title, which we can search on safely
            if (spec.Conf is { Title: null })
                return await FindByTitleAsync(entity, api, "SeqOperatorApiKey_" + entity.Uid(), defaultNamespace, cancellationToken);

            return null;
        }

        /// <inheritdoc />
        protected override async Task<V1ApiKeyInfo?> GetAsync(V1ApiKey entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.ApiKeys.FindAsync(id, cancellationToken));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateUpdateAsync(V1Instance instance, V1ApiKey entity, V1ApiKeyConf? conf, CancellationToken cancellationToken)
        {
            var ns = await Lookup.ResolveNamespaceAsync(entity.Namespace(), cancellationToken);
            if (ns is null)
                throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: cannot retrieve namespace.");

            var setTitle = await CanSetTitleAsync(instance, entity, cancellationToken);
            if (setTitle == false && conf?.Title != null)
                return "title cannot be set explicitly";

            // refused outright rather than assigned partially, so the key in Seq is left as it was
            if (conf?.Permissions is { Length: > 0 } permissions && IsDeploymentToken(instance, entity) == false)
                if (GetDeniedPermissions(instance, ns, permissions) is { Count: > 0 } denied)
                    return $"referenced Seq instance does not permit assigning {string.Join(", ", denied)} from this namespace";

            return null;
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateCreateAsync(V1Instance instance, V1ApiKey entity, V1ApiKeyConf? conf, CancellationToken cancellationToken)
        {
            if (entity.Spec.Init?.Validate(conf) is string msg)
                return msg;

            return await base.ValidateCreateAsync(instance, entity, conf, cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1ApiKey entity, SeqConnection api, V1ApiKeyConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            // create a new entity
            var create = new ApiKeyEntity();
            ApplyToApi(entity, create, conf);

            // starting values, which later reconciles leave alone
            if (entity.Spec.Init?.InputSettings?.MinimumLevel is Shared.V1LogEventLevel minimumLevel)
                create.InputSettings.MinimumLevel = SeqApiMapping.ToApi(minimumLevel);

            // the Secret may already exist, and hold the token to give the key
            var (secretName, secretNamespace) = GetSecretName(entity);
            var secret = await Kube.GetAsync<V1Secret>(secretName, secretNamespace, cancellationToken);
            if (secret is not null)
            {
                // left by an earlier ApiKey of the same name, deleted and created again before the garbage collector
                // removed the Secret: its token is that key's, and the Secret goes once the collector reaches it
                if (IsOwnedByOtherApiKey(secret, entity))
                    throw new RetryException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is waiting for Secret {secretName}, which belonged to an earlier ApiKey, to be deleted.");

                if (secret.IsOwnedByEntity(entity) == false)
                {
                    // a Secret of the user's own is never written to, so the token Seq would generate could not be kept
                    create.Token = ReadSecretValue(secret, SECRET_TOKEN_KEY_NAME)
                        ?? throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: Secret {secretName} exists and was not created by this ApiKey, so the operator does not write to it; give it a '{SECRET_TOKEN_KEY_NAME}' for the key to use, or name a Secret that does not exist yet.");
                }
                else if (entity.Spec.SecretRef is not null)
                {
                    create.Token = ReadSecretValue(secret, SECRET_TOKEN_KEY_NAME);
                }
            }

            // submit the new key to the API
            var self = await api.ApiKeys.AddAsync(create, cancellationToken);

            // update the secret with the endpoint and the token which may be from the server; Seq only returns the token
            // now, so a key whose token could not be stored is useless and is removed rather than left to be duplicated
            try
            {
                await ApplySecretAsync(entity, api.Client.ServerUrl, EmptyToNull(self.Token) ?? EmptyToNull(create.Token), cancellationToken);
            }
            catch (Exception e)
            {
                await DeleteOrphanAsync(instance, entity, api, self.Id, e, cancellationToken);
                throw;
            }

            // newly created ID
            return self.Id;
        }

        /// <summary>
        /// Returns whether <paramref name="secret"/> is owned by an ApiKey other than <paramref name="entity"/>, such as an
        /// earlier one of the same name that has since been deleted.
        /// </summary>
        /// <param name="secret"></param>
        /// <param name="entity"></param>
        /// <returns></returns>
        internal static bool IsOwnedByOtherApiKey(V1Secret secret, V1ApiKey entity)
        {
            return secret.Metadata?.OwnerReferences?.Any(i => i.Kind == "ApiKey" && i.ApiVersion?.StartsWith("seq.k8s.datalust.co/") == true && i.Uid != entity.Uid()) == true;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1ApiKey entity, SeqConnection api, string id, V1ApiKeyInfo? info, V1ApiKeyConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            await ApplySecretAsync(entity, api.Client.ServerUrl, null, cancellationToken);

            var data = await api.ApiKeys.FindAsync(id, cancellationToken);
            if (ApplyToApi(entity, data, conf))
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} updating ApiKey in Seq with id: {Id}", EntityTypeName, entity.Namespace(), entity.Name(), id);
                await api.ApiKeys.UpdateAsync(data, cancellationToken);
            }
            else
            {
                Logger.LogDebug("{EntityTypeName} {EntityNamespace}/{EntityName} ApiKey {Id} in Seq is unchanged.", EntityTypeName, entity.Namespace(), entity.Name(), id);
            }
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            await api.ApiKeys.RemoveAsync(await api.ApiKeys.FindAsync(id, cancellationToken), cancellationToken);
        }

        /// <summary>
        /// Gets the name and namespace of the Secret the ApiKey writes to: the one <c>secretRef</c> names, or
        /// <c>&lt;name&gt;-seq-apikey</c>. It must be in the ApiKey's namespace.
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        (string Name, string Namespace) GetSecretName(V1ApiKey entity)
        {
            var secretName = entity.Spec.SecretRef?.Name ?? entity.Name() + "-seq-apikey";
            var secretNamespace = entity.Spec.SecretRef?.NamespaceProperty ?? entity.Namespace();
            if (secretNamespace != entity.Namespace())
                throw new RetryException($"ApiKey {entity.Namespace()}/{entity.Name()} could not deploy: Secret must be in same namespace as ApiKey.");

            return (secretName, secretNamespace);
        }

        /// <summary>
        /// Returns the value of <paramref name="key"/> in <paramref name="secret"/>, or <c>null</c> if it has none or an
        /// empty one.
        /// </summary>
        /// <param name="secret"></param>
        /// <param name="key"></param>
        /// <returns></returns>
        internal static string? ReadSecretValue(V1Secret secret, string key)
        {
            if (secret.Data is { } data && data.TryGetValue(key, out var buf) && buf is { Length: > 0 })
                return Encoding.UTF8.GetString(buf);

            if (secret.StringData is { } stringData && stringData.TryGetValue(key, out var value))
                return EmptyToNull(value);

            return null;
        }

        /// <summary>
        /// Sets the endpoint and the token in a Secret the operator owns, each only if given, and returns whether that
        /// changes the Secret. The values are staged in <see cref="V1Secret.StringData"/>, ready for an update.
        /// </summary>
        /// <param name="secret"></param>
        /// <param name="endpoint"></param>
        /// <param name="token"></param>
        /// <returns></returns>
        internal static bool ApplySecretData(V1Secret secret, string? endpoint, string? token)
        {
            var changed = false;

            foreach (var (key, value) in new[] { (SECRET_ENDPOINT_KEY_NAME, endpoint), (SECRET_TOKEN_KEY_NAME, token) })
            {
                if (string.IsNullOrWhiteSpace(value) || ReadSecretValue(secret, key) == value)
                    continue;

                secret.StringData ??= new Dictionary<string, string>();
                secret.StringData[key] = value;
                changed = true;
            }

            return changed;
        }

        /// <summary>
        /// Brings the ApiKey's Secret up to date: creates it if it does not exist, and writes the endpoint and the token
        /// to it if the operator owns it and they have changed. A Secret the operator did not create is the user's, and
        /// is neither written to nor deleted. A Secret the ApiKey created under a name <c>secretRef</c> no longer gives
        /// is deleted, once the token it holds has been carried over; Seq never shows a token again.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="endpoint"></param>
        /// <param name="token">The token, if it is known: only when the key has just been created.</param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task ApplySecretAsync(V1ApiKey entity, string? endpoint, string? token, CancellationToken cancellationToken)
        {
            var (secretName, secretNamespace) = GetSecretName(entity);

            // the Secret is found by its name, whoever made it
            var secret = await Kube.GetAsync<V1Secret>(secretName, secretNamespace, cancellationToken);

            // and those this ApiKey made under earlier names, which still hold the token
            var previous = (await Kube.ListAsync<V1Secret>(entity.Namespace(), $"seq.k8s.datalust.co/apikey={entity.Name()}", cancellationToken: cancellationToken))
                .Where(i => i.IsOwnedByEntity(entity) && i.Name() != secretName)
                .ToList();
            var previousToken = previous.Select(i => ReadSecretValue(i, SECRET_TOKEN_KEY_NAME)).FirstOrDefault(i => i is not null);

            if (secret is null)
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} referenced secret {SecretName} which does not exist: creating.", EntityTypeName, entity.Namespace(), entity.Name(), secretName);
                var create = new V1Secret()
                {
                    Metadata = new V1ObjectMeta()
                    {
                        NamespaceProperty = secretNamespace,
                        Name = secretName,
                        Labels = new Dictionary<string, string>() { ["seq.k8s.datalust.co/apikey"] = entity.Name() },
                    },
                }.WithOwnerReference(entity);
                ApplySecretData(create, endpoint, token ?? previousToken);
                secret = await Kube.CreateAsync(create, cancellationToken);
            }
            else if (secret.IsOwnedByEntity(entity))
            {
                // the owner reference names the version the ApiKey was created through
                var ownerChanged = secret.Metadata.OwnerReferences.Any(i => i.Uid == entity.Uid() && i.ApiVersion != entity.ApiVersion);
                secret.RefreshOwnerReference(entity);

                if (ApplySecretData(secret, endpoint, token ?? (ReadSecretValue(secret, SECRET_TOKEN_KEY_NAME) is null ? previousToken : null)) || ownerChanged)
                {
                    secret = await Kube.UpdateAsync(secret, cancellationToken);
                    Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} updated secret {SecretName}.", EntityTypeName, entity.Namespace(), entity.Name(), secret.Name());
                }
                else
                {
                    Logger.LogDebug("{EntityTypeName} {EntityNamespace}/{EntityName} secret {SecretName} is unchanged.", EntityTypeName, entity.Namespace(), entity.Name(), secret.Name());
                }
            }
            else
            {
                Logger.LogDebug("{EntityTypeName} {EntityNamespace}/{EntityName} secret {SecretName} was not created by this ApiKey, leaving it as it is.", EntityTypeName, entity.Namespace(), entity.Name(), secret.Name());
            }

            // the Secrets left under earlier names: the token is now in the current one, unless that is the user's and
            // holds some other token, in which case the earlier one is kept rather than lose the key's token for good
            var currentToken = ReadSecretValue(secret, SECRET_TOKEN_KEY_NAME);
            foreach (var old in previous)
            {
                if (ReadSecretValue(old, SECRET_TOKEN_KEY_NAME) is string oldToken && oldToken != currentToken)
                {
                    Logger.LogWarning("{EntityTypeName} {EntityNamespace}/{EntityName} keeps secret {OldSecretName}, which it created earlier: it holds the key's token, and secret {SecretName}, which it did not create, holds another. Delete {OldSecretName} once the token is no longer needed.", EntityTypeName, entity.Namespace(), entity.Name(), old.Name(), secret.Name(), old.Name());
                    continue;
                }

                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} deleting secret {OldSecretName}, which secretRef no longer names.", EntityTypeName, entity.Namespace(), entity.Name(), old.Name());
                await Kube.DeleteAsync(old, cancellationToken);
            }

            // apply the reference to the secret to the apikey
            entity.Status.SecretRef = new V1SecretReference() { Name = secret.Name(), NamespaceProperty = secret.Namespace() };
        }

        /// <summary>
        /// Translates a <see cref="ApiKeyEntity"/> to a <see cref="V1ApiKeyInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        V1ApiKeyInfo ToInfo(ApiKeyEntity source)
        {
            return new V1ApiKeyInfo()
            {
                TokenPrefix = source.TokenPrefix,
                Title = source.Title,
                IsDefault = source.IsDefault,
                OwnerId = source.OwnerId,
                Permissions = source.AssignedPermissions.Select(ToInfo).ToArray(),
                InputSettings = ToInfo(source.InputSettings),
            };
        }

        /// <summary>
        /// Translates a <see cref="Permission"/> to a <see cref="V1ApiKeyPermission"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        V1ApiKeyPermission ToInfo(Permission source) => source switch
        {
            Permission.Undefined => V1ApiKeyPermission.Undefined,
            Permission.Public => V1ApiKeyPermission.Public,
            Permission.Ingest => V1ApiKeyPermission.Ingest,
            Permission.Read => V1ApiKeyPermission.Read,
            Permission.Write => V1ApiKeyPermission.Write,
            Permission.Setup => V1ApiKeyPermission.Setup,
            Permission.Project => V1ApiKeyPermission.Project,
            Permission.System => V1ApiKeyPermission.System,
            Permission.Organization => V1ApiKeyPermission.Organization,
            _ => throw new NotImplementedException(),
        };

        /// <summary>
        /// Translates a <see cref="InputSettingsPart"/> to a <see cref="V1ApiKeyInputSettings"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static V1ApiKeyInputSettings ToInfo(InputSettingsPart source)
        {
            return new V1ApiKeyInputSettings()
            {
                // a value need not be a string in Seq; anything else shows as its JSON
                AppliedProperties = EventPropertyValues.ToDictionary(source.AppliedProperties).ToDictionary(i => i.Key, i => EventPropertyValues.ToText(i.Value)),
                Filter = source.Filter is { } filter ? V1DescriptiveFilter.FromApi(filter) : null,
                UseServerTimestamps = source.UseServerTimestamps,
                MinimumLevel = source.MinimumLevel is { } level ? SeqApiMapping.ToInfo(level) : null,
            };
        }

        /// <summary>
        /// Applies the configuration to an <see cref="ApiKeyEntity"/> for creating or updating, and returns whether that
        /// changes it.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <returns></returns>
        bool ApplyToApi(V1ApiKey entity, ApiKeyEntity target, V1ApiKeyConf? conf)
        {
            return ApplyToApi(target, conf?.Title ?? "SeqOperatorApiKey_" + entity.Uid(), conf);
        }

        /// <summary>
        /// Applies <paramref name="title"/> and the configuration to an <see cref="ApiKeyEntity"/>, and returns whether
        /// that changes it. Fields the configuration leaves out are left as they are; <c>permissions</c> and
        /// <c>appliedProperties</c> replace what the key has when they are set.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="title"></param>
        /// <param name="conf"></param>
        /// <returns></returns>
        internal static bool ApplyToApi(ApiKeyEntity target, string title, V1ApiKeyConf? conf)
        {
            var changed = false;

            if (target.Title != title)
            {
                target.Title = title;
                changed = true;
            }

            // the order Seq lists permissions in means nothing
            if (conf?.Permissions is { } permissions)
            {
                var desired = permissions.Select(ToApi).Distinct().ToList();
                if (target.AssignedPermissions.ToHashSet().SetEquals(desired) == false)
                {
                    target.AssignedPermissions.Clear();
                    foreach (var permission in desired)
                        target.AssignedPermissions.Add(permission);

                    changed = true;
                }
            }

            if (conf?.InputSettings is { } inputSettings)
            {
                target.InputSettings ??= new InputSettingsPart();
                changed |= SeqApiMapping.ApplyToApi(target.InputSettings, new V1AppInstanceInputSettings()
                {
                    AppliedProperties = inputSettings.AppliedProperties?.ToDictionary(i => i.Key, i => EventPropertyValues.FromText(i.Value)),
                    Filter = inputSettings.Filter,
                    UseServerTimestamps = inputSettings.UseServerTimestamps,
                    MinimumLevel = inputSettings.MinimumLevel,
                });
            }

            return changed;
        }

        /// <summary>
        /// Transforms the entity version of <see cref="V1ApiKeyPermission"/> into the API version.
        /// </summary>
        /// <param name="permission"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        static Permission ToApi(V1ApiKeyPermission permission) => permission switch
        {
            V1ApiKeyPermission.Undefined => Permission.Undefined,
            V1ApiKeyPermission.Public => Permission.Public,
            V1ApiKeyPermission.Ingest => Permission.Ingest,
            V1ApiKeyPermission.Read => Permission.Read,
            V1ApiKeyPermission.Write => Permission.Write,
            V1ApiKeyPermission.Setup => Permission.Setup,
            V1ApiKeyPermission.Project => Permission.Project,
            V1ApiKeyPermission.System => Permission.System,
            V1ApiKeyPermission.Organization => Permission.Organization,
            _ => throw new NotImplementedException(),
        };

    }

}
