using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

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
                create.InputSettings.MinimumLevel = ToApi(minimumLevel);

            // entity specifies an existing secret, this may be a token source
            if (entity.Spec.SecretRef is not null)
            {
                var secret = await Lookup.ResolveSecretRefAsync(entity.Spec.SecretRef, entity.Namespace(), cancellationToken);
                if (secret is not null)
                    if (secret.Data.TryGetValue(SECRET_TOKEN_KEY_NAME, out var tokenBuf))
                        create.Token = Encoding.UTF8.GetString(tokenBuf);
            }

            // submit the new key to the API
            var self = await api.ApiKeys.AddAsync(create, cancellationToken);

            // update the secret with the endpoint and the token which may be from the server; Seq only returns the token
            // now, so a key whose token could not be stored is useless and is removed rather than left to be duplicated
            try
            {
                await ApplySecretAsync(entity, api.Client.ServerUrl, EmptyToNull(self.Token) ?? EmptyToNull(create.Token), defaultNamespace, cancellationToken);
            }
            catch (Exception e)
            {
                await DeleteOrphanAsync(instance, entity, api, self.Id, e, cancellationToken);
                throw;
            }

            // newly created ID
            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1ApiKey entity, SeqConnection api, string id, V1ApiKeyInfo? info, V1ApiKeyConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            await ApplySecretAsync(entity, api.Client.ServerUrl, null, defaultNamespace, cancellationToken);
            await api.ApiKeys.UpdateAsync(ApplyToApi(entity, await api.ApiKeys.FindAsync(id, cancellationToken), conf), cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            await api.ApiKeys.RemoveAsync(await api.ApiKeys.FindAsync(id, cancellationToken), cancellationToken);
        }

        /// <summary>
        /// Queries for the related object with the specified type.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="apikey"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<T?> FindRelatedAsync<T>(V1ApiKey apikey, CancellationToken cancellationToken)
            where T : k8s.IKubernetesObject<V1ObjectMeta>
        {
            var l = await Kube.ListAsync<T>(apikey.Namespace(), $"seq.k8s.datalust.co/apikey={apikey.Name()}", cancellationToken: cancellationToken);
            return l.FirstOrDefault();
        }

        /// <summary>
        /// Applies the client secret.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="endpoint"></param>
        /// <param name="token"></param>
        /// <param name="defaultNamespace"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task ApplySecretAsync(V1ApiKey entity, string? endpoint, string? token, string defaultNamespace, CancellationToken cancellationToken)
        {
            var secretName = entity.Spec.SecretRef?.Name ?? entity.Name() + "-seq-apikey";
            var secretNamespace = entity.Spec.SecretRef?.NamespaceProperty ?? entity.Namespace();
            if (secretNamespace != entity.Namespace())
                throw new RetryException($"ApiKey {entity.Namespace()}/{entity.Name()} could not deploy: Secret must be in same namespace as ApiKey.");

            // find existing secret or create
            var secret = await FindRelatedAsync<V1Secret>(entity, cancellationToken);

            // we have an existing secret, owned by us
            if (secret is not null && secret.IsOwnedByEntity(entity))
            {
                // existing secret does not match our specification
                if (secret.Name() != secretName || secret.Namespace() != secretNamespace)
                {
                    await Kube.DeleteAsync(secret, cancellationToken);
                    secret = null;
                }
            }

            // no secret remaining, but we need one
            if (secret is null)
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} referenced secret {SecretName} which does not exist: creating.", EntityTypeName, entity.Namespace(), entity.Name(), secretName);
                secret = await Kube.CreateAsync(
                    new V1Secret()
                    {
                        Metadata = new V1ObjectMeta()
                        {
                            NamespaceProperty = secretNamespace,
                            Name = secretName,
                            Labels = new Dictionary<string, string>() { ["seq.k8s.datalust.co/apikey"] = entity.Name() },
                        },
                    }.WithOwnerReference(entity),
                    cancellationToken);
            }

            // only apply actual values if we are the owner
            if (secret.IsOwnedByEntity(entity))
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} referenced secret {SecretName}: updating.", EntityTypeName, entity.Namespace(), entity.Name(), secret.Name());
                secret.RefreshOwnerReference(entity);
                secret.StringData ??= new Dictionary<string, string>();

                // ensure the endpoint exists, possible empty, if we're retrieving an existing ApiKey
                if (!string.IsNullOrWhiteSpace(endpoint))
                {
                    secret.StringData[SECRET_ENDPOINT_KEY_NAME] = endpoint;
                    Logger.LogDebug("{EntityTypeName} {EntityNamespace}/{EntityName} updated secret {SecretName} with endpoint", EntityTypeName, entity.Namespace(), entity.Name(), secret.Name());
                }

                // ensure the key exists, possible empty, if we're retrieving an existing ApiKey
                if (!string.IsNullOrWhiteSpace(token))
                {
                    secret.StringData[SECRET_TOKEN_KEY_NAME] = token;
                    Logger.LogDebug("{EntityTypeName} {EntityNamespace}/{EntityName} updated secret {SecretName} with token", EntityTypeName, entity.Namespace(), entity.Name(), secret.Name());
                }

                secret = await Kube.UpdateAsync(secret, cancellationToken);
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} successfully updated secret {SecretName}", EntityTypeName, entity.Namespace(), entity.Name(), secret.Name());
            }
            else
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} secret {SecretName} exists but is not owned by this ApiKey, skipping update", EntityTypeName, entity.Namespace(), entity.Name(), secret.Name());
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
        V1ApiKeyInputSettings ToInfo(InputSettingsPart source)
        {
            return new V1ApiKeyInputSettings()
            {
                AppliedProperties = source.AppliedProperties.GroupBy(i => i.Name).ToDictionary(i => i.Key, i => (string?)i.First().Value),
                Filter = ToInfo(source.Filter),
                UseServerTimestamps = source.UseServerTimestamps,
                MinimumLevel = source.MinimumLevel != null ? ToInfo(source.MinimumLevel.Value) : null,
            };
        }

        /// <summary>
        /// Transforms a <see cref="DescriptiveFilterPart"/> to a <see cref="V1DescriptiveFilter"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        V1DescriptiveFilter ToInfo(DescriptiveFilterPart source) => new V1DescriptiveFilter()
        {
            DescriptionIsExcluded = source.DescriptionIsExcluded,
            Description = source.Description,
            Filter = source.Filter,
            FilterNonStrict = source.FilterNonStrict,
        };

        /// <summary>
        /// Translates a <see cref="V1LogEventLevel"/> to a <see cref="V1LogEventLevel"/>
        /// </summary>
        /// <param name="level"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        Shared.V1LogEventLevel ToInfo(global::Seq.Api.Model.LogEvents.LogEventLevel level) => level switch
        {
            global::Seq.Api.Model.LogEvents.LogEventLevel.Verbose => Shared.V1LogEventLevel.Verbose,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Debug => Shared.V1LogEventLevel.Debug,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Information => Shared.V1LogEventLevel.Information,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Warning => Shared.V1LogEventLevel.Warning,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Error => Shared.V1LogEventLevel.Error,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Fatal => Shared.V1LogEventLevel.Fatal,
            _ => throw new NotImplementedException(),
        };

        /// <summary>
        /// Creates an <see cref="ApiKeyEntity"/> for creating or updating.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <returns></returns>
        ApiKeyEntity ApplyToApi(V1ApiKey entity, ApiKeyEntity target, V1ApiKeyConf? conf)
        {
            var title = conf?.Title ?? "SeqOperatorApiKey_" + entity.Uid();
            if (title is not null)
                target.Title = title;

            if (conf?.Permissions != null)
                ApplyToApi(target, conf.Permissions);

            if (conf?.InputSettings != null)
                ApplyToApi(target.InputSettings, conf.InputSettings);

            return target;
        }

        /// <summary>
        /// Transforms the entity version of <see cref="V1ApiKeyPermission"/> into the API version.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="permissions"></param>
        /// <returns></returns>
        void ApplyToApi(ApiKeyEntity target, V1ApiKeyPermission[] permissions)
        {
            target.AssignedPermissions.Clear();
            foreach (var i in permissions)
                target.AssignedPermissions.Add(ToApi(i));
        }

        /// <summary>
        /// Transforms the entity version of <see cref="V1ApiKeyPermission"/> into the API version.
        /// </summary>
        /// <param name="permission"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        Permission ToApi(V1ApiKeyPermission permission) => permission switch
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


        /// <summary>
        /// Applies the <see cref="V1ApiKeyInputSettings"/> to the API version.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="source"></param>
        /// <returns></returns>
        void ApplyToApi(InputSettingsPart target, V1ApiKeyInputSettings source)
        {
            target.AppliedProperties.Clear();
            foreach (var kvp in source.AppliedProperties ?? [])
                target.AppliedProperties.Add(new EventPropertyPart(kvp.Key, kvp.Value));

            if (source.Filter is not null)
                ApplyToApi(target.Filter, source.Filter);

            if (source.UseServerTimestamps is bool b)
                target.UseServerTimestamps = b;

            if (source.MinimumLevel is Shared.V1LogEventLevel l)
                target.MinimumLevel = ToApi(l);
        }

        /// <summary>
        /// Applies the <see cref="V1DescriptiveFilter"/> to the API version.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="source"></param>
        void ApplyToApi(DescriptiveFilterPart target, V1DescriptiveFilter source)
        {
            if (source.DescriptionIsExcluded is bool descriptionIsExcluded)
                target.DescriptionIsExcluded = descriptionIsExcluded;
            if (source.Description is string description)
                target.Description = description;
            if (source.Filter is string filter)
                target.Filter = filter;
            if (source.FilterNonStrict is string filterNonStrict)
                target.FilterNonStrict = filterNonStrict;
        }

        /// <summary>
        /// Transforms a <see cref="V1LogEventLevel"/> to a <see cref="V1LogEventLevel"/>
        /// </summary>
        /// <param name="level"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        global::Seq.Api.Model.LogEvents.LogEventLevel ToApi(Shared.V1LogEventLevel level) => level switch
        {
            Shared.V1LogEventLevel.Verbose => global::Seq.Api.Model.LogEvents.LogEventLevel.Verbose,
            Shared.V1LogEventLevel.Debug => global::Seq.Api.Model.LogEvents.LogEventLevel.Debug,
            Shared.V1LogEventLevel.Information => global::Seq.Api.Model.LogEvents.LogEventLevel.Information,
            Shared.V1LogEventLevel.Warning => global::Seq.Api.Model.LogEvents.LogEventLevel.Warning,
            Shared.V1LogEventLevel.Error => global::Seq.Api.Model.LogEvents.LogEventLevel.Error,
            Shared.V1LogEventLevel.Fatal => global::Seq.Api.Model.LogEvents.LogEventLevel.Fatal,
            _ => throw new NotImplementedException(),
        };

    }

}
