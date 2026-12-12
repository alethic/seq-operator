using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.ApiKey;
using Alethic.Seq.Operator.Options;
using Alethic.Seq.Operator.Shared;

using k8s;
using k8s.Autorest;
using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Rbac;
using KubeOps.Abstractions.Reconciliation;
using KubeOps.Abstractions.Reconciliation.Controller;
using KubeOps.KubernetesClient;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Seq.Api;
using Seq.Api.Client;
using Seq.Api.Model.Settings;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Reconciles Instances: deploys Seq in the cluster for an Instance that does not name a remote Seq, and applies
    /// the Instance's configuration to Seq through its API.
    /// </summary>
    // Namespaces are read, never written: an Instance's permissions can admit entities from every namespace or from
    // those matching a selector, and both are evaluated against the namespace object itself. Nothing infers this from
    // the controller's entity types, so without it the generated role omits namespaces and has to be patched by hand
    // wherever it is copied.
    [EntityRbac(typeof(V1Namespace), Verbs = RbacVerb.Get | RbacVerb.List | RbacVerb.Watch)]
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Service), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1ServiceAccount), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1StatefulSet), Verbs = RbacVerb.All)]
    // The data volume's claim is created by the StatefulSet, never by the operator; it is read so that the login
    // Secret can name it as an owner, and live as long as the data that Secret's password unlocks, and updated to grow
    // it when the Instance's capacity is raised.
    [EntityRbac(typeof(V1PersistentVolumeClaim), Verbs = RbacVerb.Get | RbacVerb.List | RbacVerb.Watch | RbacVerb.Update)]
    [EntityRbac(typeof(V1ApiKey), Verbs = RbacVerb.All)]
    public partial class V1InstanceController :
        V1Controller<V1Instance, V1InstanceSpec, V1InstanceStatus, V1InstanceConf, V1InstanceInfo>,
        IEntityController<V1Instance>
    {

        /// <summary>
        /// Lowercase letters a generated password draws from: all but <c>l</c>, which is easily mistaken for
        /// <c>1</c> or <c>I</c>.
        /// </summary>
        const string PasswordLowerChars = "abcdefghijkmnopqrstuvwxyz";

        /// <summary>
        /// Uppercase letters a generated password draws from: all but <c>I</c>, which is easily mistaken for
        /// <c>1</c> or <c>l</c>.
        /// </summary>
        const string PasswordUpperChars = "ABCDEFGHJKLMNOPQRSTUVWXYZ";

        /// <summary>
        /// Digits a generated password draws from.
        /// </summary>
        const string PasswordDigitChars = "0123456789";

        /// <summary>
        /// Special characters a generated password draws from.
        /// </summary>
        const string PasswordSpecialChars = @"!#$%&'()*+,-./:;<=>?@[\]_";

        /// <summary>
        /// Every character a generated password draws from.
        /// </summary>
        const string PasswordChars = PasswordLowerChars + PasswordUpperChars + PasswordDigitChars + PasswordSpecialChars;

        /// <summary>
        /// Generates a new random password from a cryptographically secure source, containing at least one lowercase
        /// letter, uppercase letter, digit and special character.
        /// </summary>
        /// <returns></returns>
        internal static string GeneratePassword(int length)
        {
            if (length < 4)
                throw new ArgumentOutOfRangeException(nameof(length), "Password must allow one character of each class.");

            // draw uniformly from the whole set and reject the rare result missing a class, rather than placing one of
            // each at fixed positions, which would make those positions guessable
            while (true)
            {
                var password = RandomNumberGenerator.GetString(PasswordChars, length);
                if (password.AsSpan().IndexOfAny(PasswordLowerChars) >= 0 &&
                    password.AsSpan().IndexOfAny(PasswordUpperChars) >= 0 &&
                    password.AsSpan().IndexOfAny(PasswordDigitChars) >= 0 &&
                    password.AsSpan().IndexOfAny(PasswordSpecialChars) >= 0)
                    return password;
            }
        }

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="kube"></param>
        /// <param name="cache"></param>
        /// <param name="lookup"></param>
        /// <param name="options"></param>
        /// <param name="logger"></param>
        public V1InstanceController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1InstanceController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <summary>
        /// Calculates the hash of the password with the given salt.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="password"></param>
        /// <returns></returns>
        public string CalculatePasswordHash(V1Instance instance, string password)
        {
            var instanceNamespace = instance.Namespace();
            var instanceName = instance.Name();

            return Cache.GetOrCreate((typeof(V1InstanceController), nameof(CalculatePasswordHash), instanceNamespace, instanceName, password), e =>
            {
                var salt = SHA256.HashData(Encoding.UTF8.GetBytes($"{instanceNamespace}/{instanceName}"))[0..16];
                var hash = SeqPasswordHash.Calculate(password, salt);
                var b64e = SeqPasswordHash.ToBase64(hash, salt);
                e.SetAbsoluteExpiration(DateTimeOffset.Now.AddHours(1));
                return b64e;
            })!;
        }

        /// <inheritdoc />
        protected override string EntityTypeName => "Instance";

        /// <inheritdoc />
        protected override async Task<V1Instance> Reconcile(V1Instance instance, CancellationToken cancellationToken)
        {
            // reject what can't be applied before changing anything
            if (InstanceSettings.ValidateAuth(instance.Spec.Conf?.Auth) is { } invalid)
                throw new InvalidOperationException($"{EntityTypeName} {instance.Namespace()}/{instance.Name()} is invalid: {invalid}");

            // deploy locally if no remote specified; otherwise remove what an earlier deployment left running
            if (instance.Spec.Remote is null)
                instance = await ReconcileDeploymentAsync(instance, instance.Spec.Deployment ?? new V1InstanceDeploymentSpec(), cancellationToken);
            else
                instance = await DeleteDeploymentAsync(instance, cancellationToken);

            // open connection to Seq
            var api = await GetInstanceConnectionAsync(instance, cancellationToken);
            if (api == null)
                throw new InvalidOperationException($"{EntityTypeName} {instance.Namespace()}:{instance.Name()} failed to retrieve API client.");

            try
            {
                // get existing info
                var info = await GetInfoAsync(api, cancellationToken);
                if (info is null)
                    throw new InvalidOperationException($"{EntityTypeName} {instance.Namespace()}/{instance.Name()} cannot be loaded from API.");

                // configuration was specified
                if (instance.Spec.Conf is { } conf)
                {
                    await PutConfAsync(instance, api, info, conf, cancellationToken);
                    info = await GetInfoAsync(api, cancellationToken);
                }

                // retrieve and copy applied settings to status; comparisons above use what Seq returns, or the hashes of
                // what was sent, never status info, so secrets can be redacted here without being rewritten each time
                instance.Status.Info = RedactSecrets(info, instance.Status.LastAppliedHashes);
                instance = await Kube.UpdateStatusAsync(instance, cancellationToken);
                return instance;
            }
            catch (SeqApiException e)
            {
                EvictIfRejected(instance, api, e);
                throw;
            }
        }

        /// <summary>
        /// Reconciles the deployment information, if present.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<V1Instance> ReconcileDeploymentAsync(V1Instance instance, V1InstanceDeploymentSpec deployment, CancellationToken cancellationToken)
        {
            var loginSecret = await ReconcileDeploymentLoginSecretAsync(instance, deployment, cancellationToken);
            var adminApiKey = await ReconcileDeploymentAdminApiKeyAsync(instance, deployment, cancellationToken);
            var serviceAccount = await ReconcileDeploymentServiceAccountAsync(instance, deployment, cancellationToken);
            var service = await ReconcileDeploymentServiceAsync(instance, deployment, cancellationToken);
            await ReconcileDeploymentStatefulSetAsync(instance, deployment, loginSecret, serviceAccount, service, cancellationToken);
            await ReconcileDeploymentDataVolumeAsync(instance, deployment, cancellationToken);

            instance.Status.Deployment = new V1InstanceDeploymentStatus();
            instance.Status.Deployment.Endpoint = InstanceSettings.ServiceEndpoint(service.Name(), service.Namespace(), Options.ClusterDomain, ServicePort(deployment));
            instance.Status.Deployment.LoginSecretRef = new V1SecretReference() { Name = loginSecret.Name(), NamespaceProperty = loginSecret.Namespace() };
            instance.Status.Deployment.TokenSecretRef = adminApiKey.Status.SecretRef;
            return await Kube.UpdateStatusAsync(instance, cancellationToken);
        }

        /// <summary>
        /// Removes what the operator deployed for an Instance that now names a remote Seq: the StatefulSet, Service,
        /// ServiceAccount and the ApiKey it used with the deployed Seq, each only if the Instance owns it, and the
        /// deployment's status, so that nothing reaches the deployed Seq any more. The data volume's claim and the
        /// login Secret are kept: they hold Seq's data and the only password that opens it, and switching back to a
        /// deployment picks both up again.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<V1Instance> DeleteDeploymentAsync(V1Instance instance, CancellationToken cancellationToken)
        {
            var changed = false;

            if (await GetRelatedObject<V1StatefulSet>(instance, "stateful-set", cancellationToken) is { } statefulSet && statefulSet.IsOwnedByEntity(instance))
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} names a remote Seq: deleting StatefulSet {Name} (its data volume is kept).", EntityTypeName, instance.Namespace(), instance.Name(), statefulSet.Name());
                await Kube.DeleteAsync(statefulSet, cancellationToken);
                changed = true;
            }

            if (await GetRelatedObject<V1Service>(instance, "service", cancellationToken) is { } service && service.IsOwnedByEntity(instance))
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} names a remote Seq: deleting Service {Name}.", EntityTypeName, instance.Namespace(), instance.Name(), service.Name());
                await Kube.DeleteAsync(service, cancellationToken);
                changed = true;
            }

            if (await GetRelatedObject<V1ServiceAccount>(instance, "service-account", cancellationToken) is { } serviceAccount && serviceAccount.IsOwnedByEntity(instance))
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} names a remote Seq: deleting ServiceAccount {Name}.", EntityTypeName, instance.Namespace(), instance.Name(), serviceAccount.Name());
                await Kube.DeleteAsync(serviceAccount, cancellationToken);
                changed = true;
            }

            if (await GetRelatedObject<V1ApiKey>(instance, "operator-token", cancellationToken) is { } apiKey && apiKey.IsOwnedByEntity(instance))
            {
                // The key's ID is one the deployed Seq gave it. Its finalizer deletes by ID through the Instance's
                // connection, which now reaches the remote Seq, where the same ID may be an unrelated key: forget the
                // ID first, so the finalizer leaves Seq alone. The key goes with the deployed Seq's data.
                if (string.IsNullOrEmpty(apiKey.Status.Id) == false)
                {
                    apiKey.Status.Id = null;
                    apiKey = await Kube.UpdateStatusAsync(apiKey, cancellationToken);
                }

                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} names a remote Seq: deleting ApiKey {Name}.", EntityTypeName, instance.Namespace(), instance.Name(), apiKey.Name());
                await Kube.DeleteAsync(apiKey, cancellationToken);
                changed = true;
            }

            if (instance.Status.Deployment is not null)
            {
                instance.Status.Deployment = null;
                instance = await Kube.UpdateStatusAsync(instance, cancellationToken);
                changed = true;
            }

            // a connection cached for the deployed Seq must not be used for the remote one
            if (changed)
                InstanceConnectionCache.Evict(Cache, instance);

            return instance;
        }

        /// <summary>
        /// Port of the Service through which a deployed Seq is reached.
        /// </summary>
        /// <param name="deployment"></param>
        /// <returns></returns>
        static int ServicePort(V1InstanceDeploymentSpec deployment) => deployment.Service?.Port ?? 80;

        /// <summary>
        /// Port in the Seq container that serves the UI and API. Above 1024, so that Seq needs no privilege to listen
        /// on it and can run as any user; the Service maps its own port to it.
        /// </summary>
        internal const int ContainerUiPort = 8080;

        /// <summary>
        /// Port in the Seq container that accepts only ingestion.
        /// </summary>
        internal const int ContainerIngestionPort = 5341;

        /// <summary>
        /// Name of the pod volume holding the ServiceAccount token projected for workload identity.
        /// </summary>
        internal const string WorkloadIdentityVolumeName = "workload-identity-token";

        /// <summary>
        /// Folder the workload identity token is mounted in: where the Azure Workload Identity webhook puts it, so that
        /// anything written for that finds it too.
        /// </summary>
        internal const string WorkloadIdentityMountPath = "/var/run/secrets/azure/tokens";

        /// <summary>
        /// Name of the workload identity token's file in <see cref="WorkloadIdentityMountPath"/>.
        /// </summary>
        internal const string WorkloadIdentityTokenFileName = "azure-identity-token";

        /// <summary>
        /// Queries for the deployment object of the specified type and component name.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="instance"></param>
        /// <param name="resource"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<T?> GetRelatedObject<T>(V1Instance instance, string resource, CancellationToken cancellationToken)
            where T : IKubernetesObject<V1ObjectMeta>
        {
            var l = await Kube.ListAsync<T>(instance.Namespace(), $"seq.k8s.datalust.co/instance={instance.Name()},seq.k8s.datalust.co/resource={resource}", cancellationToken: cancellationToken);
            return l.FirstOrDefault();
        }

        /// <summary>
        /// Reconciles the secret with the deployment state.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        /// <exception cref="RetryException"></exception>
        async Task<V1Secret> ReconcileDeploymentLoginSecretAsync(V1Instance instance, V1InstanceDeploymentSpec deployment, CancellationToken cancellationToken)
        {
            var operatorLoginSecretName = deployment.LoginSecretRef?.Name ?? instance.Name() + "-operator-login";
            var operatorLoginSecretNamespace = deployment.LoginSecretRef?.NamespaceProperty ?? instance.Namespace();
            if (operatorLoginSecretNamespace != instance.Namespace())
                throw new RetryException($"Instance {instance.Namespace()}/{instance.Name()} could not deploy: LoginSecret must be in same namespace as Instance.");

            // the claim holding Seq's data, which the StatefulSet creates some time after it is itself created; the
            // Secret is owned by it once it exists, so that the password lives as long as the data it unlocks
            var dataVolumeClaim = await Kube.GetAsync<V1PersistentVolumeClaim>(LoginSecretOwnership.DataVolumeClaimName(instance), instance.Namespace(), cancellationToken);

            // looked up by name, so a Secret the user supplied is found and used as it is
            var operatorLoginSecret = await Kube.GetAsync<V1Secret>(operatorLoginSecretName, operatorLoginSecretNamespace, cancellationToken);

            // login Secrets the operator created for this Instance, or one of the same name before it, under another
            // name: the Secret's name has been changed since, and theirs may be the credentials the data volume holds
            var previousLoginSecrets = (await Kube.ListAsync<V1Secret>(instance.Namespace(), $"seq.k8s.datalust.co/instance={instance.Name()},seq.k8s.datalust.co/resource=operator-login", cancellationToken: cancellationToken))
                .Where(i => i.Name() != operatorLoginSecretName && (i.IsOwnedByEntity(instance) || LoginSecretOwnership.IsAdoptable(i, instance)))
                .ToList();

            // no secret, but we need one
            if (operatorLoginSecret is null)
            {
                var secret = new V1Secret() { Metadata = new V1ObjectMeta() { NamespaceProperty = operatorLoginSecretNamespace, Name = operatorLoginSecretName } }.WithOwnerReference(instance);

                // keep the credentials Seq was set up with, rather than generating ones it would not accept
                if (previousLoginSecrets.FirstOrDefault(i => i.Data?.ContainsKey("password") == true) is { } previous)
                {
                    Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} deployment required Secret {OperatorLoginSecretName} which does not exist: creating with the credentials from Secret {PreviousLoginSecretName}.", EntityTypeName, instance.Namespace(), instance.Name(), operatorLoginSecretName, previous.Name());
                    secret.Data = new Dictionary<string, byte[]>(previous.Data);
                }
                else
                {
                    Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} deployment required Secret {OperatorLoginSecretName} which does not exist: creating.", EntityTypeName, instance.Namespace(), instance.Name(), operatorLoginSecretName);
                }

                ApplyDeploymentLoginSecret(instance, deployment, secret);
                ApplyDeploymentResource(instance, deployment, "operator-login", secret);
                LoginSecretOwnership.ApplyOwners(secret, instance, dataVolumeClaim);
                operatorLoginSecret = await Kube.CreateAsync(secret, cancellationToken);
            }
            else if (LoginSecretOwnership.IsAdoptable(operatorLoginSecret, instance))
            {
                // an earlier Instance of the same name created this Secret, and the data volume it left behind was
                // set up with these passwords: take the Secret over rather than replacing them
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} deployment found Secret {OperatorLoginSecretName} left by an earlier Instance of the same name: adopting it and its credentials.", EntityTypeName, instance.Namespace(), instance.Name(), operatorLoginSecretName);
                LoginSecretOwnership.ApplyOwners(operatorLoginSecret, instance, dataVolumeClaim);
            }

            // we have a secret at this point, and it is owned by us, we can ensure the login information is set to defaults
            if (operatorLoginSecret.IsOwnedByEntity(instance))
            {
                ApplyDeploymentLoginSecret(instance, deployment, operatorLoginSecret);
                ApplyDeploymentResource(instance, deployment, "operator-login", operatorLoginSecret);
                LoginSecretOwnership.ApplyOwners(operatorLoginSecret, instance, dataVolumeClaim);

                operatorLoginSecret = await Kube.UpdateAsync(operatorLoginSecret, cancellationToken);
            }

            // only once the current Secret holds the credentials, remove the ones it replaced; one whose credentials
            // it does not hold, such as when the current Secret is one the user supplied, may hold the only password
            // the data volume accepts, and is kept
            foreach (var previous in previousLoginSecrets)
            {
                if (previous.IsOwnedByEntity(instance) == false)
                    continue;

                if (LoginSecretOwnership.CanRetire(previous, operatorLoginSecret))
                    await Kube.DeleteAsync(previous, cancellationToken);
                else
                    Logger.LogDebug("{EntityTypeName} {EntityNamespace}/{EntityName} keeps Secret {PreviousLoginSecretName}: login Secret {OperatorLoginSecretName} does not hold its credentials, which may be the ones Seq's data volume was set up with.", EntityTypeName, instance.Namespace(), instance.Name(), previous.Name(), operatorLoginSecretName);
            }

            return operatorLoginSecret;
        }

        /// <summary>
        /// Applies the deployment information to the login secret.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="adminSecret"></param>
        V1Secret ApplyDeploymentLoginSecret(V1Instance instance, V1InstanceDeploymentSpec deployment, V1Secret adminSecret)
        {
            adminSecret.Data ??= new Dictionary<string, byte[]>();
            adminSecret.StringData ??= new Dictionary<string, string>();

            // default username
            if (adminSecret.Data.ContainsKey("username") == false)
                adminSecret.StringData["username"] = "admin";

            // default password
            if (adminSecret.Data.ContainsKey("password") == false)
                adminSecret.StringData["password"] = GeneratePassword(20);

            // default firstRun password
            if (adminSecret.Data.ContainsKey("firstRun") == false)
                adminSecret.StringData["firstRun"] = GeneratePassword(20);

            return adminSecret;
        }

        /// <summary>
        /// Reconciles the token with the deployment state.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<V1ApiKey> ReconcileDeploymentAdminApiKeyAsync(V1Instance instance, V1InstanceDeploymentSpec deployment, CancellationToken cancellationToken)
        {
            var operatorTokenApiKey = await GetRelatedObject<V1ApiKey>(instance, "operator-token", cancellationToken);

            var operatorTokenApiKeyName = instance.Name() + "-operator";
            var operatorTokenApiKeyNamespace = deployment.TokenSecretRef?.NamespaceProperty ?? instance.Namespace();
            if (operatorTokenApiKeyNamespace != instance.Namespace())
                throw new RetryException($"Instance {instance.Namespace()}/{instance.Name()} could not deploy: ApiKey must be in same namespace as Instance.");

            // we have an existing secret, owned by us
            if (operatorTokenApiKey is not null && operatorTokenApiKey.IsOwnedByEntity(instance))
            {
                // existing apikey does not match our specification
                if (operatorTokenApiKey.Name() != operatorTokenApiKeyName || operatorTokenApiKey.Namespace() != operatorTokenApiKeyNamespace)
                {
                    await Kube.DeleteAsync(operatorTokenApiKey, cancellationToken);
                    operatorTokenApiKey = null;
                }
            }

            // no apikey remaining, but we need one
            if (operatorTokenApiKey is null)
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} deployment required ApiKey {OperatorTokenApiKeyName} which does not exist: creating.", EntityTypeName, instance.Namespace(), instance.Name(), operatorTokenApiKeyName);
                operatorTokenApiKey = await Kube.CreateAsync(
                    ApplyDeploymentResource(
                        instance,
                        deployment,
                        "operator-token",
                        ApplyDeploymentAdminApiKey(
                            instance,
                            deployment,
                            new V1ApiKey() { Metadata = new V1ObjectMeta() { NamespaceProperty = operatorTokenApiKeyNamespace, Name = operatorTokenApiKeyName } }.WithOwnerReference(instance))),
                    cancellationToken);
            }

            // we have a apikey at this point, and it is owned by us, we can ensure the login information is set to defaults
            if (operatorTokenApiKey.IsOwnedByEntity(instance))
            {
                ApplyDeploymentAdminApiKey(instance, deployment, operatorTokenApiKey);
                ApplyDeploymentResource(instance, deployment, "operator-token", operatorTokenApiKey);

                operatorTokenApiKey = await Kube.UpdateAsync(operatorTokenApiKey, cancellationToken);
            }

            return operatorTokenApiKey;
        }

        /// <summary>
        /// Applies the given deployment information to the specified apikey.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="apikey"></param>
        /// <returns></returns>
        V1ApiKey ApplyDeploymentAdminApiKey(V1Instance instance, V1InstanceDeploymentSpec deployment, V1ApiKey apikey)
        {
            apikey.Spec ??= new V1ApiKeySpec();
            apikey.Spec.InstanceRef = new V1InstanceReference() { Name = instance.Name(), Namespace = instance.Namespace() };
            apikey.Spec.SecretRef = deployment.TokenSecretRef;
            apikey.Spec.Conf = new V1ApiKeyConf();
            apikey.Spec.Conf.Permissions = [V1ApiKeyPermission.Public, V1ApiKeyPermission.Ingest, V1ApiKeyPermission.Read, V1ApiKeyPermission.Write, V1ApiKeyPermission.Project, V1ApiKeyPermission.System, V1ApiKeyPermission.Organization];
            return apikey;
        }

        /// <summary>
        /// Reconciles the service account with the deployment state.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<V1ServiceAccount> ReconcileDeploymentServiceAccountAsync(V1Instance instance, V1InstanceDeploymentSpec deployment, CancellationToken cancellationToken)
        {
            var serviceAccount = await GetRelatedObject<V1ServiceAccount>(instance, "service-account", cancellationToken);

            var serviceAccountName = deployment.ServiceAccountName ?? instance.Name() + "-server";
            var serviceAccountNamespace = instance.Namespace();

            // we have an existing service account, owned by us
            if (serviceAccount is not null && serviceAccount.IsOwnedByEntity(instance))
            {
                // existing service account does not match our specification
                if (serviceAccount.Name() != serviceAccountName || serviceAccount.Namespace() != serviceAccountNamespace)
                {
                    await Kube.DeleteAsync(serviceAccount, cancellationToken);
                    serviceAccount = null;
                }
            }

            // no service account remaining, but we need one
            if (serviceAccount is null)
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} deployment required ServiceAccount {ServiceAccountName} which does not exist: creating.", EntityTypeName, instance.Namespace(), instance.Name(), serviceAccountName);
                serviceAccount = await Kube.CreateAsync(
                    ApplyDeploymentResource(
                        instance,
                        deployment,
                        "service-account",
                        new V1ServiceAccount() { Metadata = new V1ObjectMeta() { NamespaceProperty = serviceAccountNamespace, Name = serviceAccountName } }.WithOwnerReference(instance)),
                    cancellationToken);
            }

            // we have a service account at this point; if it is owned by us, bring its labels up to date
            if (serviceAccount.IsOwnedByEntity(instance))
            {
                ApplyDeploymentResource(instance, deployment, "service-account", serviceAccount);
                serviceAccount = await Kube.UpdateAsync(serviceAccount, cancellationToken);
            }

            return serviceAccount;
        }

        /// <summary>
        /// Reconciles the stateful set with the deployment state.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="adminSecret"></param>
        /// <param name="serviceAccount"></param>
        /// <param name="service"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<V1StatefulSet> ReconcileDeploymentStatefulSetAsync(V1Instance instance, V1InstanceDeploymentSpec deployment, V1Secret adminSecret, V1ServiceAccount serviceAccount, V1Service service, CancellationToken cancellationToken)
        {
            var statefulSet = await GetRelatedObject<V1StatefulSet>(instance, "stateful-set", cancellationToken);

            var statefulSetName = LoginSecretOwnership.StatefulSetName(instance);
            var statefulSetNamespace = instance.Namespace();

            // we have an existing stateful set, owned by us
            if (statefulSet is not null && statefulSet.IsOwnedByEntity(instance))
            {
                // existing stateful set does not match our specification
                if (statefulSet.Name() != statefulSetName || statefulSet.Namespace() != statefulSetNamespace)
                {
                    await Kube.DeleteAsync(statefulSet, cancellationToken);
                    statefulSet = null;
                }
            }

            // no stateful set remaining, but we need one
            if (statefulSet is null)
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} deployment required StatefulSet {StatefulSetName} which does not exist: creating.", EntityTypeName, instance.Namespace(), instance.Name(), statefulSetName);
                statefulSet = await Kube.CreateAsync(
                    ApplyDeploymentResource(
                        instance,
                        deployment,
                        "stateful-set",
                        ApplyDeploymentStatefulSet(
                            instance,
                            deployment,
                            new V1StatefulSet() { Metadata = new V1ObjectMeta() { NamespaceProperty = instance.Namespace(), Name = statefulSetName } }.WithOwnerReference(instance),
                            adminSecret,
                            serviceAccount,
                            service)),
                    cancellationToken);
            }

            // we have a stateful set at this point, and it must be owned by us
            if (statefulSet.IsOwnedByEntity(instance) == false)
                throw new RetryException($"Instance {instance.Namespace()}/{instance.Name()} could not deploy: StatefulSet conflict. Set is not owned by instance.");

            // update object if required
            ApplyDeploymentStatefulSet(instance, deployment, statefulSet, adminSecret, serviceAccount, service);
            ApplyDeploymentResource(instance, deployment, "stateful-set", statefulSet);
            return await Kube.UpdateAsync(statefulSet, cancellationToken);
        }

        /// <summary>
        /// Grows the data volume's claim to the deployment's capacity. The StatefulSet creates the claim at the capacity in
        /// its volume claim template, which is fixed when the set is created; a larger capacity given later is applied
        /// to the claim, and the storage driver expands the volume. A smaller one can't be, and is reported.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task ReconcileDeploymentDataVolumeAsync(V1Instance instance, V1InstanceDeploymentSpec deployment, CancellationToken cancellationToken)
        {
            // the StatefulSet creates the claim some time after it is itself created
            var claim = await Kube.GetAsync<V1PersistentVolumeClaim>(LoginSecretOwnership.DataVolumeClaimName(instance), instance.Namespace(), cancellationToken);
            if (claim is null)
                return;

            var desired = DataVolumeCapacity.Desired(deployment);

            if (DataVolumeCapacity.IsShrink(claim, desired))
            {
                var note = $"Instance {instance.Namespace()}/{instance.Name()} asks for a data volume of {desired}, but PersistentVolumeClaim {claim.Namespace()}/{claim.Name()} already requests {DataVolumeCapacity.Requested(claim)}, and a volume can't be shrunk. The claim is left as it is.";
                Logger.LogWarning("{Note}", note);
                await ReconcileWarningAsync(instance, "DataVolumeShrink", note, cancellationToken);
                return;
            }

            if (DataVolumeCapacity.Grow(claim, desired) == false)
                return;

            Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} growing PersistentVolumeClaim {ClaimName} to {Capacity}.", EntityTypeName, instance.Namespace(), instance.Name(), claim.Name(), desired);

            try
            {
                await Kube.UpdateAsync(claim, cancellationToken);
            }
            catch (HttpOperationException e) when (e.Response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.UnprocessableEntity)
            {
                // most often a storage class that does not allow volume expansion; Seq keeps running on the volume it has
                var note = $"Instance {instance.Namespace()}/{instance.Name()} could not grow PersistentVolumeClaim {claim.Namespace()}/{claim.Name()} to {desired}: {e.Response.Content}";
                Logger.LogWarning("{Note}", note);
                await ReconcileWarningAsync(instance, "DataVolumeGrow", note, cancellationToken);
            }
        }

        /// <summary>
        /// Applies the given deployment information to the specified StatefulSet.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="statefulSet"></param>
        /// <param name="adminSecret"></param>
        /// <param name="serviceAccount"></param>
        /// <param name="service"></param>
        internal V1StatefulSet ApplyDeploymentStatefulSet(V1Instance instance, V1InstanceDeploymentSpec deployment, V1StatefulSet statefulSet, V1Secret adminSecret, V1ServiceAccount serviceAccount, V1Service service)
        {
            statefulSet.Spec ??= new();
            // spec.serviceName cannot be changed once the StatefulSet exists, so it is only set on creation. Sets created
            // by earlier versions name the ServiceAccount instead of the Service; they keep it, which only costs per-pod DNS.
            statefulSet.Spec.ServiceName ??= service.Name();
            statefulSet.Spec.PodManagementPolicy = "OrderedReady";
            statefulSet.Spec.Replicas = 1;
            statefulSet.Spec.UpdateStrategy ??= new V1StatefulSetUpdateStrategy();
            statefulSet.Spec.UpdateStrategy.Type = "RollingUpdate";
            statefulSet.Spec.UpdateStrategy.RollingUpdate ??= new V1RollingUpdateStatefulSetStrategy();
            statefulSet.Spec.UpdateStrategy.RollingUpdate.MaxUnavailable = 1;

            // The volume claim template is written only when the StatefulSet is created: Kubernetes rejects any change to
            // it afterwards, and with it every other change to the set. A later capacity is applied to the claim itself
            // (ReconcileDeploymentDataVolumeAsync); a later storage class can't be applied at all.
            statefulSet.Spec.VolumeClaimTemplates ??= new List<V1PersistentVolumeClaim>();
            if (statefulSet.Spec.VolumeClaimTemplates.Any(i => i.Name() == LoginSecretOwnership.DataVolumeClaimTemplateName) == false)
            {
                var vct = new V1PersistentVolumeClaim();
                vct.EnsureMetadata();
                vct.Metadata.Name = LoginSecretOwnership.DataVolumeClaimTemplateName;
                vct.Spec = new V1PersistentVolumeClaimSpec();
                vct.Spec.AccessModes = new List<string>() { "ReadWriteOnce" };
                vct.Spec.VolumeMode = "Filesystem";
                vct.Spec.StorageClassName = deployment.Persistence?.StorageClassName;
                vct.Spec.Resources = new V1VolumeResourceRequirements();
                vct.Spec.Resources.Requests = new Dictionary<string, ResourceQuantity>() { ["storage"] = DataVolumeCapacity.Desired(deployment) };
                statefulSet.Spec.VolumeClaimTemplates.Add(vct);
            }

            // get and update template object
            var template = statefulSet.Spec.Template ??= new V1PodTemplateSpec();
            ApplyDeploymentResource(instance, deployment, "pod", template);

            // apply match labels from template
            statefulSet.Spec.Selector ??= new V1LabelSelector();
            statefulSet.Spec.Selector.MatchLabels ??= new Dictionary<string, string>();
            statefulSet.Spec.Selector.MatchLabels.Clear();
            statefulSet.Spec.Selector.MatchLabels["seq.k8s.datalust.co/instance"] = instance.Name();
            statefulSet.Spec.Selector.MatchLabels["seq.k8s.datalust.co/resource"] = "pod";

            template.Spec ??= new V1PodSpec();
            template.Spec.ServiceAccountName = serviceAccount.Name();
            template.Spec.ImagePullSecrets = deployment.ImagePullSecrets;
            template.Spec.NodeSelector = deployment.NodeSelector;
            template.Spec.Affinity = deployment.Affinity;
            template.Spec.Tolerations = deployment.Tolerations;
            template.Spec.TopologySpreadConstraints = deployment.TopologySpreadConstraints;
            template.Spec.RestartPolicy = deployment.RestartPolicy ?? "Always";
            template.Spec.TerminationGracePeriodSeconds = deployment.TerminationGracePeriodSeconds;
            template.Spec.SecurityContext = deployment.PodSecurityContext;

            template.Spec.Containers ??= new List<V1Container>();
            var container = template.Spec.Containers.FirstOrDefault(i => i.Name == "seq");
            if (container is null)
                template.Spec.Containers.Add(container = new V1Container() { Name = "seq" });

            container.Image = deployment.Image ?? Options.DefaultImage;
            container.ImagePullPolicy = deployment.ImagePullPolicy ?? "IfNotPresent";

            container.Env ??= new List<V1EnvVar>();
            container.Env.Clear();
            container.Env.Add(new V1EnvVar() { Name = "ACCEPT_EULA", Value = "Y" });
            container.Env.Add(new V1EnvVar() { Name = "SEQ_API_CANONICALURI", Value = deployment.CanonicalUri ?? InstanceSettings.ServiceEndpoint(service.Name(), service.Namespace(), Options.ClusterDomain, ServicePort(deployment)) });
            container.Env.Add(new V1EnvVar() { Name = "SEQ_API_LISTENURIS", Value = $"http://localhost:{ContainerUiPort},http://localhost:{ContainerIngestionPort}" });
            container.Env.Add(new V1EnvVar() { Name = "SEQ_FIRSTRUN_ADMINUSERNAME", ValueFrom = new V1EnvVarSource() { SecretKeyRef = new V1SecretKeySelector() { Key = "username", Name = adminSecret.Name(), Optional = false } } });

            // The admin password Seq is set up with on an empty volume: the Secret's firstRun password, which the
            // operator replaces with password once it signs in, or password itself in a Secret the user supplied
            // without one. Without either Seq refuses to start on an empty volume.
            if ((LoginSecretValue(adminSecret, "firstRun") ?? LoginSecretValue(adminSecret, "password")) is { } firstRun)
                container.Env.Add(new V1EnvVar() { Name = "SEQ_FIRSTRUN_ADMINPASSWORDHASH", Value = CalculatePasswordHash(instance, firstRun) });

            // Seq reads a federated token from the file this names, for Entra ID's SignedAssertionFile credential type
            if (deployment.WorkloadIdentity is not null)
                container.Env.Add(new V1EnvVar() { Name = "AZURE_FEDERATED_TOKEN_FILE", Value = $"{WorkloadIdentityMountPath}/{WorkloadIdentityTokenFileName}" });

            if (deployment.Env is { Count: > 0 } env)
                foreach (var i in env)
                    container.Env.Add(i);

            container.EnvFrom ??= new List<V1EnvFromSource>();
            container.EnvFrom.Clear();
            if (deployment.EnvFrom is { Count: > 0 } envFrom)
                foreach (var i in envFrom)
                    container.EnvFrom.Add(i);

            container.Ports ??= new List<V1ContainerPort>();
            container.Ports.Clear();
            container.Ports.Add(new V1ContainerPort() { ContainerPort = ContainerIngestionPort, Name = "ingestion", Protocol = "TCP" });
            container.Ports.Add(new V1ContainerPort() { ContainerPort = ContainerUiPort, Name = "ui", Protocol = "TCP" });

            // Seq listens on unprivileged ports. It still runs as root by default: data volumes created by earlier
            // versions are owned by root, and a pod running as another user could not write them. A security context
            // given on the deployment replaces this one outright; one that drops every capability must add back
            // NET_BIND_SERVICE, which the Seq executable carries as a file capability and cannot start without.
            container.SecurityContext = deployment.SecurityContext ?? new V1SecurityContext() { RunAsUser = 0 };

            container.VolumeMounts ??= new List<V1VolumeMount>(0);
            container.VolumeMounts.Clear();
            container.VolumeMounts.Add(new V1VolumeMount() { MountPath = "/data", Name = LoginSecretOwnership.DataVolumeClaimTemplateName });

            // The ServiceAccount's token for workload identity, projected for the audience the identity provider
            // expects. The kubelet replaces it before it expires, and Seq reads it afresh at each sign-in.
            template.Spec.Volumes = template.Spec.Volumes?.Where(i => i.Name != WorkloadIdentityVolumeName).ToList();
            if (deployment.WorkloadIdentity is { } workloadIdentity)
            {
                template.Spec.Volumes ??= new List<V1Volume>();
                template.Spec.Volumes.Add(new V1Volume()
                {
                    Name = WorkloadIdentityVolumeName,
                    Projected = new V1ProjectedVolumeSource()
                    {
                        Sources = new List<V1VolumeProjection>()
                        {
                            new V1VolumeProjection()
                            {
                                ServiceAccountToken = new V1ServiceAccountTokenProjection()
                                {
                                    Audience = workloadIdentity.Audience ?? V1InstanceDeploymentWorkloadIdentitySpec.DefaultAudience,
                                    ExpirationSeconds = workloadIdentity.ExpirationSeconds ?? V1InstanceDeploymentWorkloadIdentitySpec.DefaultExpirationSeconds,
                                    Path = WorkloadIdentityTokenFileName,
                                },
                            },
                        },
                    },
                });

                container.VolumeMounts.Add(new V1VolumeMount() { MountPath = WorkloadIdentityMountPath, Name = WorkloadIdentityVolumeName, ReadOnlyProperty = true });
            }

            if (template.Spec.Volumes is { Count: 0 })
                template.Spec.Volumes = null;

            // A probe given on the deployment replaces ours outright rather than merging into it. Merging would let a
            // caller set one field and silently inherit the rest of ours, so the probe they read back would be neither
            // what they wrote nor what we chose; and it offers no way to clear a field we set. This follows the same
            // shape as Resources below, which is a straight pass-through of what the caller supplied.
            container.LivenessProbe = deployment.LivenessProbe ?? new V1Probe()
            {
                HttpGet = new V1HTTPGetAction() { Port = "ui", Path = "/health" },
                FailureThreshold = 3,
                InitialDelaySeconds = 0,
                PeriodSeconds = 10,
                SuccessThreshold = 1,
                TimeoutSeconds = 1,
            };

            container.ReadinessProbe = deployment.ReadinessProbe ?? new V1Probe()
            {
                HttpGet = new V1HTTPGetAction() { Port = "ui", Path = "/health" },
                FailureThreshold = 3,
                InitialDelaySeconds = 0,
                PeriodSeconds = 10,
                SuccessThreshold = 1,
                TimeoutSeconds = 1,
            };

            container.StartupProbe = deployment.StartupProbe ?? new V1Probe()
            {
                HttpGet = new V1HTTPGetAction() { Port = "ui", Path = "/health" },
                FailureThreshold = 30,
                PeriodSeconds = 10,
            };

            container.Resources ??= new V1ResourceRequirements();
            container.Resources.Claims = deployment.Resources?.Claims;
            container.Resources.Limits = deployment.Resources?.Limits;
            container.Resources.Requests = deployment.Resources?.Requests;

            return statefulSet;
        }

        /// <summary>
        /// Reads the value of <paramref name="key"/> from a login Secret, whether it was just set in its string data or
        /// read back in its data, or <c>null</c> if it has none.
        /// </summary>
        /// <param name="secret"></param>
        /// <param name="key"></param>
        /// <returns></returns>
        static string? LoginSecretValue(V1Secret secret, string key)
        {
            if (secret.StringData is { } stringData && stringData.TryGetValue(key, out var value))
                return value;

            if (secret.Data is { } data && data.TryGetValue(key, out var buf))
                return Encoding.UTF8.GetString(buf);

            return null;
        }

        /// <summary>
        /// Reconciles the service with the deployment state.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<V1Service> ReconcileDeploymentServiceAsync(V1Instance instance, V1InstanceDeploymentSpec deployment, CancellationToken cancellationToken)
        {
            var service = await GetRelatedObject<V1Service>(instance, "service", cancellationToken);

            var serviceName = deployment.Service?.Name ?? instance.Name();
            var serviceNamespace = instance.Namespace();

            // we have an existing service, owned by us
            if (service is not null && service.IsOwnedByEntity(instance))
            {
                // existing service does not match our specification
                if (service.Name() != serviceName || service.Namespace() != serviceNamespace)
                {
                    await Kube.DeleteAsync(service, cancellationToken);
                    service = null;
                }
            }

            // no service remaining, but we need one
            if (service is null)
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} deployment required Service {ServiceName} which does not exist: creating.", EntityTypeName, instance.Namespace(), instance.Name(), serviceName);
                service = await Kube.CreateAsync(
                    ApplyDeploymentResource(
                        instance,
                        deployment,
                        "service",
                        ApplyDeploymentService(
                            instance,
                            deployment,
                            new V1Service() { Metadata = new V1ObjectMeta() { NamespaceProperty = instance.Namespace(), Name = serviceName } }.WithOwnerReference(instance))),
                    cancellationToken);
            }

            // we have a service at this point, and it must be owned by us
            if (service.IsOwnedByEntity(instance) == false)
                throw new RetryException($"Instance {instance.Namespace()}/{instance.Name()} could not deploy: Service conflict. Set is not owned by instance.");

            // update object if required
            ApplyDeploymentService(instance, deployment, service);
            ApplyDeploymentResource(instance, deployment, "service", service);
            return await Kube.UpdateAsync(service, cancellationToken);
        }

        /// <summary>
        /// Applies the given deployment information to the specified Service.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="service"></param>
        internal static V1Service ApplyDeploymentService(V1Instance instance, V1InstanceDeploymentSpec deployment, V1Service service)
        {
            var m = service.EnsureMetadata();
            var l = m.EnsureLabels();
            var a = m.EnsureAnnotations();

            if (deployment.Service is { Labels: { } labels })
                foreach (var kvp in labels)
                    l[kvp.Key] = kvp.Value;

            if (deployment.Service is { Annotations: { } annotations })
                foreach (var kvp in annotations)
                    a[kvp.Key] = kvp.Value;

            // reset selector
            service.Spec ??= new V1ServiceSpec();
            service.Spec.Selector ??= new Dictionary<string, string>();
            service.Spec.Selector.Clear();
            service.Spec.Selector["seq.k8s.datalust.co/instance"] = instance.Name();
            service.Spec.Selector["seq.k8s.datalust.co/resource"] = "pod";

            // the Service's port, whatever it is, leads to the container's named UI port
            var port = new V1ServicePort() { Port = ServicePort(deployment), TargetPort = "ui", Name = "http", Protocol = "TCP" };
            if (deployment.Service?.NodePort is int nodePort)
                port.NodePort = nodePort;

            // reset ports
            service.Spec.Ports ??= new List<V1ServicePort>();
            service.Spec.Ports.Clear();
            service.Spec.Ports.Add(port);

            // further settings
            service.Spec.Type = deployment.Service?.Type ?? "ClusterIP";
            service.Spec.ClusterIP = deployment.Service?.ClusterIP ?? "";
            service.Spec.ClusterIPs = deployment.Service?.ClusterIPs;
            service.Spec.ExternalIPs = deployment.Service?.ExternalIPs;
            service.Spec.ExternalName = deployment.Service?.ExternalName;
            service.Spec.ExternalTrafficPolicy = deployment.Service?.ExternalTrafficPolicy;
            service.Spec.InternalTrafficPolicy = deployment.Service?.InternalTrafficPolicy;
            service.Spec.IpFamilies = deployment.Service?.IpFamilies;
            service.Spec.IpFamilyPolicy = deployment.Service?.IpFamilyPolicy;
            service.Spec.LoadBalancerClass = deployment.Service?.LoadBalancerClass;
            service.Spec.LoadBalancerIP = deployment.Service?.LoadBalancerIP;
            service.Spec.LoadBalancerSourceRanges = deployment.Service?.LoadBalancerSourceRanges;
            service.Spec.PublishNotReadyAddresses = deployment.Service?.PublishNotReadyAddresses;
            service.Spec.SessionAffinity = deployment.Service?.SessionAffinity;
            service.Spec.SessionAffinityConfig = deployment.Service?.SessionAffinityConfig;
            service.Spec.TrafficDistribution = deployment.Service?.TrafficDistribution;

            return service;
        }

        /// <summary>
        /// Applies the standard labels to the given entity.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="resource"></param>
        /// <param name="entity"></param>
        /// <returns></returns>
        T ApplyDeploymentResource<T>(V1Instance instance, V1InstanceDeploymentSpec deployment, string resource, T entity)
            where T : IMetadata<V1ObjectMeta>
        {
            var m = entity.EnsureMetadata();
            var l = m.EnsureLabels();
            var a = m.EnsureAnnotations();

            // apply deployment labels
            if (deployment.Labels is { } deploymentLabels)
                foreach (var kvp in deploymentLabels)
                    l[kvp.Key] = kvp.Value;

            // apply deployment annotations
            if (deployment.Annotations is { } deploymentAnnotations)
                foreach (var kvp in deploymentAnnotations)
                    a[kvp.Key] = kvp.Value;

            // apply component labels
            l["seq.k8s.datalust.co/instance"] = instance.Name();
            l["seq.k8s.datalust.co/resource"] = resource;

            // objects created before v1 reference the Instance as v1alpha1
            entity.RefreshOwnerReference(instance);

            return entity;
        }

        /// <inheritdoc />
        public override async Task<ReconciliationResult<V1Instance>> DeletedAsync(V1Instance entity, CancellationToken cancellationToken)
        {
            // Resources that use this Instance and are being deleted with it, as when their namespace is, remove their
            // objects from Seq through it; once it is gone they can only leave them there. So the Instance waits for
            // them. Resources that are not being deleted are not waited for: they may never be.
            List<string> deleting;
            try
            {
                deleting = await ListDeletingReferencesAsync(entity, cancellationToken);
            }
            catch (Exception e)
            {
                // never hold the Instance, or the namespace it is in, on a failure to list
                Logger.LogWarning(e, "{EntityTypeName} {EntityNamespace}/{EntityName} could not list the resources that use it; deleting without waiting for them.", EntityTypeName, entity.Namespace(), entity.Name());
                return ReconciliationResult<V1Instance>.Success(entity);
            }

            if (deleting.Count == 0)
            {
                Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} deleted; no resources using it are being deleted.", EntityTypeName, entity.Namespace(), entity.Name());
                return ReconciliationResult<V1Instance>.Success(entity);
            }

            var interval = Options.Reconciliation.RetryInterval;
            var message = $"Waiting for {deleting.Count} resource(s) using the Instance to finish deleting: {string.Join(", ", deleting.Take(10))}{(deleting.Count > 10 ? ", ..." : "")}.";
            Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} {Message} Checking again in {Interval}.", EntityTypeName, entity.Namespace(), entity.Name(), message, interval);
            return ReconciliationResult<V1Instance>.Failure(entity, message, null, interval);
        }

        /// <summary>
        /// Prefix of the identifiers of the operator's finalizers.
        /// </summary>
        const string OperatorFinalizerPrefix = "seq.k8s.datalust.co/";

        /// <summary>
        /// Lists, as <c>Kind namespace/name</c>, the resources of every kind that reference <paramref name="instance"/>
        /// and are themselves being deleted.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<List<string>> ListDeletingReferencesAsync(V1Instance instance, CancellationToken cancellationToken)
        {
            var result = new List<string>();
            await AddDeletingReferencesAsync<V1ApiKey>(result, "ApiKey", instance, i => i.Spec.InstanceRef, cancellationToken);
            await AddDeletingReferencesAsync<Signals.V1Signal>(result, "Signal", instance, i => i.Spec.InstanceRef, cancellationToken);
            await AddDeletingReferencesAsync<RetentionPolicy.V1RetentionPolicy>(result, "RetentionPolicy", instance, i => i.Spec.InstanceRef, cancellationToken);
            await AddDeletingReferencesAsync<Alerts.V1Alert>(result, "Alert", instance, i => i.Spec.InstanceRef, cancellationToken);
            await AddDeletingReferencesAsync<NuGetFeeds.V1NuGetFeed>(result, "NuGetFeed", instance, i => i.Spec.InstanceRef, cancellationToken);
            await AddDeletingReferencesAsync<Apps.V1App>(result, "App", instance, i => i.Spec.InstanceRef, cancellationToken);
            await AddDeletingReferencesAsync<AppInstances.V1AppInstance>(result, "AppInstance", instance, i => i.Spec.InstanceRef, cancellationToken);
            await AddDeletingReferencesAsync<Dashboards.V1Dashboard>(result, "Dashboard", instance, i => i.Spec.InstanceRef, cancellationToken);
            return result;
        }

        /// <summary>
        /// Adds to <paramref name="result"/> the resources of type <typeparamref name="T"/>, in any namespace, that
        /// reference <paramref name="instance"/> and are being deleted.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="result"></param>
        /// <param name="kind"></param>
        /// <param name="instance"></param>
        /// <param name="instanceRefOf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task AddDeletingReferencesAsync<T>(List<string> result, string kind, V1Instance instance, Func<T, V1InstanceReference?> instanceRefOf, CancellationToken cancellationToken)
            where T : IKubernetesObject<V1ObjectMeta>
        {
            foreach (var i in await Kube.ListAsync<T>(cancellationToken: cancellationToken))
                if (IsDeletingReference(i, instanceRefOf(i), instance))
                    result.Add($"{kind} {i.Namespace()}/{i.Name()}");
        }

        /// <summary>
        /// Returns whether <paramref name="entity"/>, whose instance reference is <paramref name="instanceRef"/>, is
        /// being deleted and references <paramref name="instance"/>. A reference without a namespace names an Instance
        /// in the entity's own namespace.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="instanceRef"></param>
        /// <param name="instance"></param>
        /// <returns></returns>
        internal static bool IsDeletingReference(IKubernetesObject<V1ObjectMeta> entity, V1InstanceReference? instanceRef, V1Instance instance)
        {
            if (entity.Metadata?.DeletionTimestamp is null)
                return false;

            // one only another controller's finalizer holds removes nothing from Seq, and may be held indefinitely
            if (entity.Metadata.Finalizers?.Any(i => i.StartsWith(OperatorFinalizerPrefix, StringComparison.Ordinal)) != true)
                return false;

            if (instanceRef?.Name is not { } name || name != instance.Name())
                return false;

            var ns = string.IsNullOrEmpty(instanceRef.Namespace) ? entity.Namespace() : instanceRef.Namespace;
            return ns == instance.Namespace();
        }

        /// <summary>
        /// Queries for the specified setting.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="api"></param>
        /// <param name="name"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<T?> GetSettingValueAsync<T>(SeqConnection api, SettingName name, CancellationToken cancellationToken)
        {
            var setting = await api.Settings.FindNamedAsync(name, cancellationToken);
            if (setting is null)
                throw new InvalidOperationException($"Unknown setting.");

            return InstanceSettings.ConvertValue<T>(setting.Value);
        }

        /// <summary>
        /// Gets the value of a setting that older versions of Seq don't have, or the default where Seq doesn't have it,
        /// so that an Instance on an older Seq still reconciles. Setting it there fails as any other write does.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="api"></param>
        /// <param name="name"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<T?> GetOptionalSettingValueAsync<T>(SeqConnection api, SettingName name, CancellationToken cancellationToken)
        {
            try
            {
                var setting = await api.Settings.FindNamedAsync(name, cancellationToken);
                return setting is null ? default : InstanceSettings.ConvertValue<T>(setting.Value);
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return default;
            }
        }

        /// <summary>
        /// Gets the various info for the entity from the API.
        /// </summary>
        /// <param name="api"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        async Task<V1InstanceInfo> GetInfoAsync(SeqConnection api, CancellationToken cancellationToken)
        {
            var info = new V1InstanceInfo();
            await GetAuthSettingsAsync(api, info.Auth = new V1InstanceConfAuthenticationSpec(), cancellationToken);
            info.DataAgeWarningThresholdMilliseconds = await GetSettingValueAsync<long>(api, SettingName.DataAgeWarningThresholdMilliseconds, cancellationToken);
            info.BackupLocation = await GetSettingValueAsync<string>(api, SettingName.BackupLocation, cancellationToken);
            info.BackupsToKeep = await GetSettingValueAsync<long>(api, SettingName.BackupsToKeep, cancellationToken);
            info.BackupUtcTimeOfDay = await GetSettingValueAsync<string>(api, SettingName.BackupUtcTimeOfDay, cancellationToken);
            info.CheckForPackageUpdates = await GetSettingValueAsync<bool>(api, SettingName.CheckForPackageUpdates, cancellationToken);
            info.CheckForUpdates = await GetSettingValueAsync<bool>(api, SettingName.CheckForUpdates, cancellationToken);
            info.InstanceTitle = await GetSettingValueAsync<string>(api, SettingName.InstanceTitle, cancellationToken);
            info.MinimumFreeStorageSpace = await GetSettingValueAsync<long>(api, SettingName.MinimumFreeStorageSpace, cancellationToken);
            info.NewUserPreferences = await GetSettingValueAsync<Dictionary<string, string>>(api, SettingName.NewUserPreferences, cancellationToken);
            info.NewUserRoleIds = InstanceSettings.IdsFromSetting(await GetSettingValueAsync<string>(api, SettingName.NewUserRoleIds, cancellationToken));
            info.NewUserShowSignalIds = InstanceSettings.IdsFromSetting(await GetSettingValueAsync<string>(api, SettingName.NewUserShowSignalIds, cancellationToken));
            info.NewUserShowQueryIds = InstanceSettings.IdsFromSetting(await GetSettingValueAsync<string>(api, SettingName.NewUserShowQueryIds, cancellationToken));
            info.NewUserShowDashboardIds = InstanceSettings.IdsFromSetting(await GetSettingValueAsync<string>(api, SettingName.NewUserShowDashboardIds, cancellationToken));
            info.NewUserShowViewIds = InstanceSettings.IdsFromSetting(await GetOptionalSettingValueAsync<string>(api, SettingName.NewUserShowViewIds, cancellationToken));
            info.RequireApiKeyForWritingEvents = await GetSettingValueAsync<bool>(api, SettingName.RequireApiKeyForWritingEvents, cancellationToken);
            info.RawEventMaximumContentLength = await GetSettingValueAsync<long>(api, SettingName.RawEventMaximumContentLength, cancellationToken);
            info.RawPayloadMaximumContentLength = await GetSettingValueAsync<long>(api, SettingName.RawPayloadMaximumContentLength, cancellationToken);
            info.SearchDurationSeconds = await GetOptionalSettingValueAsync<long?>(api, SettingName.SearchDurationSeconds, cancellationToken);
            info.ServiceNameExpression = await GetOptionalSettingValueAsync<string>(api, SettingName.ServiceNameExpression, cancellationToken);
            info.TargetReplicaCount = await GetSettingValueAsync<long>(api, SettingName.TargetReplicaCount, cancellationToken);
            info.ThemeStyles = await GetSettingValueAsync<string>(api, SettingName.ThemeStyles, cancellationToken);
            info.UseGravatar = await GetOptionalSettingValueAsync<bool?>(api, SettingName.UseGravatar, cancellationToken);
            info.License = await GetLicenseInfoAsync(api, cancellationToken);
            return info;
        }

        /// <summary>
        /// Gets the license information from the API.
        /// </summary>
        /// <param name="api"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<V1InstanceInfoLicense?> GetLicenseInfoAsync(SeqConnection api, CancellationToken cancellationToken)
        {
            var license = await api.Licenses.FindCurrentAsync(cancellationToken);
            if (license is not null)
            {
                return new V1InstanceInfoLicense()
                {
                    AutomaticallyRefresh = license.AutomaticallyRefresh,
                    Clustered = license.Clustered,
                    CanRenewOnlineNow = license.CanRenewOnlineNow,
                    StorageLimitGigabytes = license.StorageLimitGigabytes,
                    IsValid = license.IsValid,
                    IsWarning = license.IsWarning,
                    IsSingleUser = license.IsSingleUser,
                    SubscriptionId = license.SubscriptionId,
                    Status = license.StatusDescription
                };
            }

            return null;
        }

        /// <summary>
        /// Gets the authentication settings from the API and writes them to <paramref name="info"/>.
        /// </summary>
        /// <param name="api"></param>
        /// <param name="info"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task GetAuthSettingsAsync(SeqConnection api, V1InstanceConfAuthenticationSpec info, CancellationToken cancellationToken)
        {
            // read whatever the provider, so that setting it with Seq's own users is not rewritten on every reconcile
            info.AutomaticallyProvisionAuthenticatedUsers = await GetSettingValueAsync<bool?>(api, SettingName.AutomaticallyProvisionAuthenticatedUsers, cancellationToken);
            info.ScimEnabled = await GetOptionalSettingValueAsync<bool?>(api, SettingName.ScimEnabled, cancellationToken);

            if (await GetSettingValueAsync<bool?>(api, SettingName.IsAuthenticationEnabled, cancellationToken) == true)
            {
                switch (await GetSettingValueAsync<string>(api, SettingName.AuthenticationProvider, cancellationToken))
                {
                    case null:
                        info.Local = new V1InstanceConfAuthenticationSpec.LocalAuth();
                        info.Local.MinimumPasswordLength = await GetOptionalSettingValueAsync<long?>(api, SettingName.MinimumPasswordLength, cancellationToken);
                        info.Local.PasswordRequiredCharacterClasses = await GetOptionalSettingValueAsync<string>(api, SettingName.PasswordRequiredCharacterClasses, cancellationToken);
                        break;
                    case "Active Directory":
                        info.ActiveDirectory = new V1InstanceConfAuthenticationSpec.ActiveDirectoryAuth();
                        info.ActiveDirectory.AutomaticAccessADGroup = await GetSettingValueAsync<string>(api, SettingName.AutomaticAccessADGroup, cancellationToken);
                        break;
                    case "Microsoft Entra ID":
                        info.Entra = new V1InstanceConfAuthenticationSpec.EntraAuth();
                        info.Entra.Authority = await GetSettingValueAsync<string>(api, SettingName.EntraIdAuthority, cancellationToken);
                        info.Entra.TenantId = await GetSettingValueAsync<string>(api, SettingName.EntraIdTenantId, cancellationToken);
                        info.Entra.ClientId = await GetSettingValueAsync<string>(api, SettingName.EntraIdClientId, cancellationToken);
                        info.Entra.ClientKey = await GetSettingValueAsync<string>(api, SettingName.EntraIdClientKey, cancellationToken);
                        info.Entra.CredentialType = await GetOptionalSettingValueAsync<string>(api, SettingName.EntraIdCredentialType, cancellationToken);
                        info.Entra.ManagedIdentityClientId = await GetOptionalSettingValueAsync<string>(api, SettingName.EntraIdManagedIdentityClientId, cancellationToken);
                        info.Entra.ClientCertificateThumbprint = await GetOptionalSettingValueAsync<string>(api, SettingName.EntraIdClientCertificateThumbprint, cancellationToken);
                        info.Entra.ClientCertificateSubject = await GetOptionalSettingValueAsync<string>(api, SettingName.EntraIdClientCertificateSubject, cancellationToken);
                        return;
                    case "OpenID Connect":
                        info.Oidc = new V1InstanceConfAuthenticationSpec.OidcAuth();
                        info.Oidc.Authority = await GetSettingValueAsync<string>(api, SettingName.OpenIdConnectAuthority, cancellationToken);
                        info.Oidc.ClientId = await GetSettingValueAsync<string>(api, SettingName.OpenIdConnectClientId, cancellationToken);
                        info.Oidc.ClientSecret = await GetSettingValueAsync<string>(api, SettingName.OpenIdConnectClientSecret, cancellationToken);
                        info.Oidc.Scopes = InstanceSettings.ScopesFromSetting(await GetSettingValueAsync<string>(api, SettingName.OpenIdConnectScopes, cancellationToken));
                        info.Oidc.MetadataAddress = await GetSettingValueAsync<string>(api, SettingName.OpenIdConnectMetadataAddress, cancellationToken);
                        info.Oidc.EndSessionRedirectUri = await GetOptionalSettingValueAsync<string>(api, SettingName.OpenIdConnectEndSessionRedirectUri, cancellationToken);
                        break;
                }
            }
        }

        /// <summary>
        /// Resolves a secret setting given either in plain text or as a reference to a Secret in the Instance's namespace.
        /// Returns <c>null</c>s when neither is given, or the referenced Secret is optional and missing. With the value
        /// comes a hash of where it was read from and of the Seq it is for, recorded in
        /// <see cref="V1InstanceStatus.LastAppliedHashes"/> once it is sent: Seq never returns these values, so this is
        /// how the operator tells whether Seq already has the current one.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="name"></param>
        /// <param name="value"></param>
        /// <param name="valueRef"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<(string? Value, string? Hash)> ResolveSecretSettingAsync(V1Instance instance, string name, string? value, V1SecretKeySelector? valueRef, CancellationToken cancellationToken)
        {
            if (value is not null && valueRef is not null)
                throw new InvalidOperationException($"{EntityTypeName} {instance.Namespace()}/{instance.Name()} is invalid: set only one of {name} and {name}Ref.");

            if (valueRef is null)
                return value is null ? (null, null) : (value, AppliedHash(instance, name, $"value={value}"));

            var (resolved, resourceVersion) = await Lookup.ResolveSecretKeyAsync(valueRef, instance.Namespace(), cancellationToken);
            return resolved is null ? (null, null) : (resolved, AppliedHash(instance, name, $"ref={valueRef.Name}/{valueRef.Key}@{resourceVersion}"));
        }

        /// <summary>
        /// Hashes the source of a write-only value together with the Seq it is sent to, so that pointing the Instance at
        /// another Seq sends the value again.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="name"></param>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static string AppliedHash(V1Instance instance, string name, string source)
        {
            var target = instance.Spec.Remote is { } remote ? $"remote={remote.Endpoint}" : $"deployment={instance.Spec.Deployment?.Endpoint ?? instance.Status.Deployment?.Endpoint}";
            return AppSettingValues.Hash([name, target, source]);
        }

        /// <summary>
        /// Returns whether the write-only value whose source hashes to <paramref name="hash"/> must be sent to Seq: it
        /// has not been sent, or its source has changed since.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="name"></param>
        /// <param name="hash"></param>
        /// <returns></returns>
        internal static bool NeedsApply(V1Instance instance, string name, string hash) =>
            instance.Status.LastAppliedHashes is not { } hashes || hashes.TryGetValue(name, out var applied) == false || applied != hash;

        /// <summary>
        /// Records that the write-only value whose source hashes to <paramref name="hash"/> has been sent to Seq, or,
        /// with a <c>null</c> hash, that the spec no longer gives one.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="name"></param>
        /// <param name="hash"></param>
        internal static void RecordApplied(V1Instance instance, string name, string? hash)
        {
            if (hash is null)
            {
                instance.Status.LastAppliedHashes?.Remove(name);
                if (instance.Status.LastAppliedHashes is { Count: 0 })
                    instance.Status.LastAppliedHashes = null;
                return;
            }

            instance.Status.LastAppliedHashes ??= new Dictionary<string, string>();
            instance.Status.LastAppliedHashes[name] = hash;
        }

        /// <summary>
        /// Name under which the hash of the applied license is recorded.
        /// </summary>
        internal const string LicenseHashName = "license";

        /// <summary>
        /// Name under which the hash of the applied Entra client key is recorded.
        /// </summary>
        internal const string EntraClientKeyHashName = "entra.clientKey";

        /// <summary>
        /// Name under which the hash of the applied OpenID Connect client secret is recorded.
        /// </summary>
        internal const string OidcClientSecretHashName = "oidc.clientSecret";

        /// <summary>
        /// Value shown in status in place of a secret setting that is set.
        /// </summary>
        internal const string RedactedValue = "<set>";

        /// <summary>
        /// Replaces the secret settings read back from Seq with <see cref="RedactedValue"/>, so that status shows whether
        /// they are set without exposing them to anyone who can read the Instance. Seq returns neither secret, so one
        /// the operator has sent, as <paramref name="appliedHashes"/> records, is shown as set too.
        /// </summary>
        /// <param name="info"></param>
        /// <param name="appliedHashes"></param>
        /// <returns></returns>
        internal static V1InstanceInfo RedactSecrets(V1InstanceInfo info, IDictionary<string, string>? appliedHashes = null)
        {
            if (info.Auth?.Entra is { } entra && (entra.ClientKey is { Length: > 0 } || appliedHashes?.ContainsKey(EntraClientKeyHashName) == true))
                entra.ClientKey = RedactedValue;

            if (info.Auth?.Oidc is { } oidc && (oidc.ClientSecret is { Length: > 0 } || appliedHashes?.ContainsKey(OidcClientSecretHashName) == true))
                oidc.ClientSecret = RedactedValue;

            return info;
        }

        /// <summary>
        /// Writes the value of the specified setting to Seq.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="instance"></param>
        /// <param name="api"></param>
        /// <param name="name"></param>
        /// <param name="value"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task PutSettingValueAsync<T>(V1Instance instance, SeqConnection api, SettingName name, T? value, CancellationToken cancellationToken)
        {
            Logger.LogDebug("{EntityTypeName} {EntityNamespace}/{EntityName} putting Seq setting {SettingName}.", EntityTypeName, instance.Namespace(), instance.Name(), name);
            var setting = await api.Settings.FindNamedAsync(name, cancellationToken);
            setting.Value = value;
            await api.Settings.UpdateAsync(setting, cancellationToken);
        }

        /// <summary>
        /// Puts the configuration to the API.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="api"></param>
        /// <param name="info"></param>
        /// <param name="conf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task PutConfAsync(V1Instance instance, SeqConnection api, V1InstanceInfo? info, V1InstanceConf conf, CancellationToken cancellationToken)
        {
            if (conf is not null)
            {
                if (conf.Auth is not null)
                    await PutAuthSettingsAsync(instance, api, info?.Auth, conf.Auth, cancellationToken);

                if (conf.DataAgeWarningThresholdMilliseconds is long dataAgeWarningThresholdMilliseconds)
                    if (info == null || info.DataAgeWarningThresholdMilliseconds != dataAgeWarningThresholdMilliseconds)
                        await PutSettingValueAsync(instance, api, SettingName.DataAgeWarningThresholdMilliseconds, dataAgeWarningThresholdMilliseconds, cancellationToken);

                if (conf.BackupLocation is string backupLocation)
                    if (info == null || info.BackupLocation != backupLocation)
                        await PutSettingValueAsync(instance, api, SettingName.BackupLocation, backupLocation, cancellationToken);

                if (conf.BackupsToKeep is long backupsToKeep)
                    if (info == null || info.BackupsToKeep != backupsToKeep)
                        await PutSettingValueAsync(instance, api, SettingName.BackupsToKeep, backupsToKeep, cancellationToken);

                if (conf.BackupUtcTimeOfDay is string backupUtcTimeOfDay)
                    if (info == null || info.BackupUtcTimeOfDay != backupUtcTimeOfDay)
                        await PutSettingValueAsync(instance, api, SettingName.BackupUtcTimeOfDay, backupUtcTimeOfDay, cancellationToken);

                if (conf.CheckForPackageUpdates is bool checkForPackageUpdates)
                    if (info == null || info.CheckForPackageUpdates != checkForPackageUpdates)
                        await PutSettingValueAsync(instance, api, SettingName.CheckForPackageUpdates, checkForPackageUpdates, cancellationToken);

                if (conf.CheckForUpdates is bool checkForUpdates)
                    if (info == null || info.CheckForUpdates != checkForUpdates)
                        await PutSettingValueAsync(instance, api, SettingName.CheckForUpdates, checkForUpdates, cancellationToken);

                if (conf.InstanceTitle is string instanceTitle)
                    if (info == null || info.InstanceTitle != instanceTitle)
                        await PutSettingValueAsync(instance, api, SettingName.InstanceTitle, instanceTitle, cancellationToken);

                if (conf.MinimumFreeStorageSpace is long minimumFreeStorageSpace)
                    if (info == null || info.MinimumFreeStorageSpace != minimumFreeStorageSpace)
                        await PutSettingValueAsync(instance, api, SettingName.MinimumFreeStorageSpace, minimumFreeStorageSpace, cancellationToken);

                // Seq keeps the preferences as a JSON object, and replaces the whole of it
                if (conf.NewUserPreferences is { } newUserPreferences)
                    if (info == null || InstanceSettings.MapEqual(info.NewUserPreferences, newUserPreferences) == false)
                        await PutSettingValueAsync(instance, api, SettingName.NewUserPreferences, newUserPreferences, cancellationToken);

                // Seq keeps each list of IDs as one comma-separated string
                await PutIdsSettingAsync(instance, api, SettingName.NewUserRoleIds, info?.NewUserRoleIds, conf.NewUserRoleIds, info == null, cancellationToken);
                await PutIdsSettingAsync(instance, api, SettingName.NewUserShowSignalIds, info?.NewUserShowSignalIds, conf.NewUserShowSignalIds, info == null, cancellationToken);
                await PutIdsSettingAsync(instance, api, SettingName.NewUserShowQueryIds, info?.NewUserShowQueryIds, conf.NewUserShowQueryIds, info == null, cancellationToken);
                await PutIdsSettingAsync(instance, api, SettingName.NewUserShowDashboardIds, info?.NewUserShowDashboardIds, conf.NewUserShowDashboardIds, info == null, cancellationToken);
                await PutIdsSettingAsync(instance, api, SettingName.NewUserShowViewIds, info?.NewUserShowViewIds, conf.NewUserShowViewIds, info == null, cancellationToken);

                if (conf.RequireApiKeyForWritingEvents is bool requireApiKeyForWritingEvents)
                    if (info == null || info.RequireApiKeyForWritingEvents != requireApiKeyForWritingEvents)
                        await PutSettingValueAsync(instance, api, SettingName.RequireApiKeyForWritingEvents, requireApiKeyForWritingEvents, cancellationToken);

                if (conf.RawEventMaximumContentLength is long rawEventMaximumContentLength)
                    if (info == null || info.RawEventMaximumContentLength != rawEventMaximumContentLength)
                        await PutSettingValueAsync(instance, api, SettingName.RawEventMaximumContentLength, rawEventMaximumContentLength, cancellationToken);

                if (conf.RawPayloadMaximumContentLength is long rawPayloadMaximumContentLength)
                    if (info == null || info.RawPayloadMaximumContentLength != rawPayloadMaximumContentLength)
                        await PutSettingValueAsync(instance, api, SettingName.RawPayloadMaximumContentLength, rawPayloadMaximumContentLength, cancellationToken);

                if (conf.SearchDurationSeconds is long searchDurationSeconds)
                    if (info == null || info.SearchDurationSeconds != searchDurationSeconds)
                        await PutSettingValueAsync(instance, api, SettingName.SearchDurationSeconds, searchDurationSeconds, cancellationToken);

                if (conf.ServiceNameExpression is string serviceNameExpression)
                    if (info == null || info.ServiceNameExpression != serviceNameExpression)
                        await PutSettingValueAsync(instance, api, SettingName.ServiceNameExpression, serviceNameExpression, cancellationToken);

                if (conf.TargetReplicaCount is long targetReplicaCount)
                    if (info == null || info.TargetReplicaCount != targetReplicaCount)
                        await PutSettingValueAsync(instance, api, SettingName.TargetReplicaCount, targetReplicaCount, cancellationToken);

                if (conf.ThemeStyles is string themeStyles)
                    if (info == null || info.ThemeStyles != themeStyles)
                        await PutSettingValueAsync(instance, api, SettingName.ThemeStyles, themeStyles, cancellationToken);

                if (conf.UseGravatar is bool useGravatar)
                    if (info == null || info.UseGravatar != useGravatar)
                        await PutSettingValueAsync(instance, api, SettingName.UseGravatar, useGravatar, cancellationToken);

                if (conf.License is { } license)
                {
                    var changed = false;
                    var current = await api.Licenses.FindCurrentAsync(cancellationToken);
                    if (current is null)
                        throw new InvalidOperationException($"{EntityTypeName} {instance.Namespace()}:{instance.Name()} failed to retrieve License: null.");

                    // Seq never returns the license text, so whether it has the current one is told by a hash of the
                    // Secret version it was read from, rather than by comparing the text
                    string? licenseHash = null;
                    if (license is { SecretKeyRef: { } secretKeyRef })
                    {
                        var (text, resourceVersion) = await Lookup.ResolveSecretKeyAsync(secretKeyRef, instance.Namespace(), cancellationToken);
                        if (text is not null)
                        {
                            licenseHash = AppliedHash(instance, LicenseHashName, $"ref={secretKeyRef.Name}/{secretKeyRef.Key}@{resourceVersion}");
                            if (NeedsApply(instance, LicenseHashName, licenseHash))
                            {
                                Logger.LogDebug("{EntityTypeName} {EntityNamespace}/{EntityName} license text changed, updating.", EntityTypeName, instance.Namespace(), instance.Name());
                                current.LicenseText = text;
                                changed = true;
                            }
                        }
                    }

                    if (license.AutomaticallyRefresh is bool automaticallyRefresh && current.AutomaticallyRefresh != automaticallyRefresh)
                    {
                        Logger.LogDebug("{EntityTypeName} {EntityNamespace}/{EntityName} AutomaticallyRefresh changed, updating.", EntityTypeName, instance.Namespace(), instance.Name());
                        current.AutomaticallyRefresh = automaticallyRefresh;
                        changed = true;
                    }

                    if (changed)
                        await api.Licenses.UpdateAsync(current, cancellationToken);

                    RecordApplied(instance, LicenseHashName, licenseHash);
                }
            }
        }

        /// <summary>
        /// Puts the given authentication configuration to the API.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="api"></param>
        /// <param name="info"></param>
        /// <param name="conf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task PutAuthSettingsAsync(V1Instance instance, SeqConnection api, V1InstanceConfAuthenticationSpec? info, V1InstanceConfAuthenticationSpec conf, CancellationToken cancellationToken)
        {
            // Each provider's own settings are written before the provider is switched to: Seq checks them as it
            // switches, and refuses a provider whose settings are incomplete.

            if (conf.Local is { } local)
            {
                if (local.MinimumPasswordLength is long minimumPasswordLength)
                    if (info?.Local?.MinimumPasswordLength != minimumPasswordLength)
                        await PutSettingValueAsync(instance, api, SettingName.MinimumPasswordLength, minimumPasswordLength, cancellationToken);

                if (local.PasswordRequiredCharacterClasses is not null)
                    if (info?.Local?.PasswordRequiredCharacterClasses != local.PasswordRequiredCharacterClasses)
                        await PutSettingValueAsync(instance, api, SettingName.PasswordRequiredCharacterClasses, local.PasswordRequiredCharacterClasses, cancellationToken);
            }

            if (conf.ActiveDirectory is { } activeDirectory)
            {
                if (activeDirectory.AutomaticAccessADGroup is not null)
                    if (info?.ActiveDirectory?.AutomaticAccessADGroup != activeDirectory.AutomaticAccessADGroup)
                        await PutSettingValueAsync(instance, api, SettingName.AutomaticAccessADGroup, activeDirectory.AutomaticAccessADGroup, cancellationToken);
            }

            if (conf.Entra is { } entra)
            {
                if (entra.Authority is not null)
                    if (info?.Entra?.Authority != entra.Authority)
                        await PutSettingValueAsync(instance, api, SettingName.EntraIdAuthority, entra.Authority, cancellationToken);

                if (entra.TenantId is not null)
                    if (info?.Entra?.TenantId != entra.TenantId)
                        await PutSettingValueAsync(instance, api, SettingName.EntraIdTenantId, entra.TenantId, cancellationToken);

                if (entra.ClientId is not null)
                    if (info?.Entra?.ClientId != entra.ClientId)
                        await PutSettingValueAsync(instance, api, SettingName.EntraIdClientId, entra.ClientId, cancellationToken);

                if (entra.CredentialType is not null)
                    if (info?.Entra?.CredentialType != entra.CredentialType)
                        await PutSettingValueAsync(instance, api, SettingName.EntraIdCredentialType, entra.CredentialType, cancellationToken);

                if (entra.ManagedIdentityClientId is not null)
                    if (info?.Entra?.ManagedIdentityClientId != entra.ManagedIdentityClientId)
                        await PutSettingValueAsync(instance, api, SettingName.EntraIdManagedIdentityClientId, entra.ManagedIdentityClientId, cancellationToken);

                if (entra.ClientCertificateThumbprint is not null)
                    if (info?.Entra?.ClientCertificateThumbprint != entra.ClientCertificateThumbprint)
                        await PutSettingValueAsync(instance, api, SettingName.EntraIdClientCertificateThumbprint, entra.ClientCertificateThumbprint, cancellationToken);

                if (entra.ClientCertificateSubject is not null)
                    if (info?.Entra?.ClientCertificateSubject != entra.ClientCertificateSubject)
                        await PutSettingValueAsync(instance, api, SettingName.EntraIdClientCertificateSubject, entra.ClientCertificateSubject, cancellationToken);

                // Seq never returns the client key, so it is sent when its source has changed since it was last sent
                var (clientKey, clientKeyHash) = await ResolveSecretSettingAsync(instance, EntraClientKeyHashName, entra.ClientKey, entra.ClientKeyRef, cancellationToken);
                if (clientKey is not null && clientKeyHash is not null && NeedsApply(instance, EntraClientKeyHashName, clientKeyHash))
                    await PutSettingValueAsync(instance, api, SettingName.EntraIdClientKey, clientKey, cancellationToken);

                RecordApplied(instance, EntraClientKeyHashName, clientKeyHash);
            }
            else
            {
                RecordApplied(instance, EntraClientKeyHashName, null);
            }

            if (conf.Oidc is { } oidc)
            {
                if (oidc.Authority is not null)
                    if (info?.Oidc?.Authority != oidc.Authority)
                        await PutSettingValueAsync(instance, api, SettingName.OpenIdConnectAuthority, oidc.Authority, cancellationToken);

                if (oidc.ClientId is not null)
                    if (info?.Oidc?.ClientId != oidc.ClientId)
                        await PutSettingValueAsync(instance, api, SettingName.OpenIdConnectClientId, oidc.ClientId, cancellationToken);

                // Seq never returns the client secret, so it is sent when its source has changed since it was last sent
                var (clientSecret, clientSecretHash) = await ResolveSecretSettingAsync(instance, OidcClientSecretHashName, oidc.ClientSecret, oidc.ClientSecretRef, cancellationToken);
                if (clientSecret is not null && clientSecretHash is not null && NeedsApply(instance, OidcClientSecretHashName, clientSecretHash))
                    await PutSettingValueAsync(instance, api, SettingName.OpenIdConnectClientSecret, clientSecret, cancellationToken);

                RecordApplied(instance, OidcClientSecretHashName, clientSecretHash);

                if (oidc.MetadataAddress is not null)
                    if (info?.Oidc?.MetadataAddress != oidc.MetadataAddress)
                        await PutSettingValueAsync(instance, api, SettingName.OpenIdConnectMetadataAddress, oidc.MetadataAddress, cancellationToken);

                if (oidc.EndSessionRedirectUri is not null)
                    if (info?.Oidc?.EndSessionRedirectUri != oidc.EndSessionRedirectUri)
                        await PutSettingValueAsync(instance, api, SettingName.OpenIdConnectEndSessionRedirectUri, oidc.EndSessionRedirectUri, cancellationToken);

                // Seq keeps the scopes as one comma-separated string
                if (oidc.Scopes is not null)
                    if (SetEqual(info?.Oidc?.Scopes, InstanceSettings.ScopesFromSetting(InstanceSettings.ScopesToSetting(oidc.Scopes))) == false)
                        await PutSettingValueAsync(instance, api, SettingName.OpenIdConnectScopes, InstanceSettings.ScopesToSetting(oidc.Scopes), cancellationToken);
            }
            else
            {
                RecordApplied(instance, OidcClientSecretHashName, null);
            }

            // switch to the provider the spec names, unless Seq already uses it; with none named, Seq's provider is left
            // as it is, and authentication is never turned off
            if (conf.Local is not null && info is null or { Local: null })
                await PutProviderAsync(instance, api, null, cancellationToken);
            else if (conf.ActiveDirectory is not null && info is null or { ActiveDirectory: null })
                await PutProviderAsync(instance, api, "Active Directory", cancellationToken);
            else if (conf.Entra is not null && info is null or { Entra: null })
                await PutProviderAsync(instance, api, "Microsoft Entra ID", cancellationToken);
            else if (conf.Oidc is not null && info is null or { Oidc: null })
                await PutProviderAsync(instance, api, "OpenID Connect", cancellationToken);

            if (conf.AutomaticallyProvisionAuthenticatedUsers is not null)
                if (info?.AutomaticallyProvisionAuthenticatedUsers != conf.AutomaticallyProvisionAuthenticatedUsers)
                    await PutSettingValueAsync(instance, api, SettingName.AutomaticallyProvisionAuthenticatedUsers, conf.AutomaticallyProvisionAuthenticatedUsers, cancellationToken);

            if (conf.ScimEnabled is not null)
                if (info?.ScimEnabled != conf.ScimEnabled)
                    await PutSettingValueAsync(instance, api, SettingName.ScimEnabled, conf.ScimEnabled, cancellationToken);
        }

        /// <summary>
        /// Puts a list of IDs to a setting that keeps it as one comma-separated string, unless Seq already has the same
        /// IDs in the same order, or the spec leaves it out.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="api"></param>
        /// <param name="name"></param>
        /// <param name="current"></param>
        /// <param name="desired"></param>
        /// <param name="force"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task PutIdsSettingAsync(V1Instance instance, SeqConnection api, SettingName name, string[]? current, string[]? desired, bool force, CancellationToken cancellationToken)
        {
            if (desired is null)
                return;

            var value = InstanceSettings.IdsToSetting(desired);
            if (force || current is null || current.SequenceEqual(InstanceSettings.IdsFromSetting(value)!) == false)
                await PutSettingValueAsync(instance, api, name, value, cancellationToken);
        }

        /// <summary>
        /// Turns authentication on with the given provider, or with Seq's own users for a <c>null</c> one.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="api"></param>
        /// <param name="provider"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task PutProviderAsync(V1Instance instance, SeqConnection api, string? provider, CancellationToken cancellationToken)
        {
            await PutSettingValueAsync(instance, api, SettingName.IsAuthenticationEnabled, true, cancellationToken);
            await PutSettingValueAsync(instance, api, SettingName.AuthenticationProvider, provider, cancellationToken);
        }

        /// <summary>
        /// Returns <c>true</c> if the sets are equal.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        bool SetEqual<T>(T[]? a, T[]? b)
        {
            if (ReferenceEquals(a, b))
                return true;

            if (a is null || b is null)
                return false;

            return a.ToHashSet().SetEquals(b.ToHashSet());
        }

    }

}
