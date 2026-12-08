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
            // deploy locally if no remote specified
            if (instance.Spec.Remote is null)
                await ReconcileDeploymentAsync(instance, instance.Spec.Deployment, cancellationToken);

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

                // retrieve and copy applied settings to status; comparisons above use what Seq returns, never status, so
                // secrets can be redacted here without causing them to be rewritten on every reconcile
                instance.Status.Info = RedactSecrets(info);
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
        async Task<V1Instance> ReconcileDeploymentAsync(V1Instance instance, V1InstanceDeploymentSpec? deployment, CancellationToken cancellationToken)
        {
            deployment ??= new V1InstanceDeploymentSpec();

            var loginSecret = await ReconcileDeploymentLoginSecretAsync(instance, deployment, cancellationToken);
            var adminApiKey = await ReconcileDeploymentAdminApiKeyAsync(instance, deployment, cancellationToken);
            var serviceAccount = await ReconcileDeploymentServiceAccountAsync(instance, deployment, cancellationToken);
            var service = await ReconcileDeploymentServiceAsync(instance, deployment, cancellationToken);
            var statefulSet = await ReconcileDeploymentStatefulSetAsync(instance, deployment, loginSecret, serviceAccount, service, cancellationToken);
            await ReconcileDeploymentDataVolumeAsync(instance, deployment, cancellationToken);

            if (service != null)
            {
                instance.Status.Deployment = new V1InstanceDeploymentStatus();
                instance.Status.Deployment.Endpoint = $"http://{service.Name()}.{service.Namespace()}.svc.cluster.local:80/";
                instance.Status.Deployment.LoginSecretRef = new V1SecretReference() { Name = loginSecret.Name(), NamespaceProperty = loginSecret.Namespace() };
                instance.Status.Deployment.TokenSecretRef = adminApiKey?.Status.SecretRef;
                instance = await Kube.SaveAsync(instance, cancellationToken);
            }
            else
            {
                if (instance.Status.Deployment is not null)
                {
                    instance.Status.Deployment = null;
                    instance = await Kube.SaveAsync(instance, cancellationToken);
                }
            }

            return instance;
        }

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
        async Task<V1Secret?> ReconcileDeploymentLoginSecretAsync(V1Instance instance, V1InstanceDeploymentSpec? deployment, CancellationToken cancellationToken)
        {
            // no deployment, we have an existing admin secret owned by us, delete
            if (deployment is null)
            {
                var existing = await GetRelatedObject<V1Secret>(instance, "operator-login", cancellationToken);
                if (existing is not null && existing.IsOwnedByEntity(instance))
                    await Kube.DeleteAsync(existing, cancellationToken);

                return null;
            }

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

            // only once the current Secret holds the credentials, remove the ones it replaced
            foreach (var previous in previousLoginSecrets)
                if (previous.IsOwnedByEntity(instance))
                    await Kube.DeleteAsync(previous, cancellationToken);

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
        async Task<V1ApiKey?> ReconcileDeploymentAdminApiKeyAsync(V1Instance instance, V1InstanceDeploymentSpec deployment, CancellationToken cancellationToken)
        {
            var operatorTokenApiKey = await GetRelatedObject<V1ApiKey>(instance, "operator-token", cancellationToken);

            // no deployment, we have an existing operator apikey owned by us, delete
            if (deployment is null && operatorTokenApiKey is not null && operatorTokenApiKey.IsOwnedByEntity(instance))
            {
                await Kube.DeleteAsync(operatorTokenApiKey, cancellationToken);
                operatorTokenApiKey = null;
            }

            // we have deployment
            if (deployment is not null)
            {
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
        async Task<V1ServiceAccount?> ReconcileDeploymentServiceAccountAsync(V1Instance instance, V1InstanceDeploymentSpec? deployment, CancellationToken cancellationToken)
        {
            var serviceAccount = await GetRelatedObject<V1ServiceAccount>(instance, "service-account", cancellationToken);

            // no deployment, we have an existing service account owned by us, delete
            if (deployment is null && serviceAccount is not null && serviceAccount.IsOwnedByEntity(instance))
            {
                await Kube.DeleteAsync(serviceAccount, cancellationToken);
                serviceAccount = null;
            }

            // we have deployment
            if (deployment is not null)
            {
                var serviceAccountName = deployment.ServiceAccountName ?? instance.Name() + "-server";
                var serviceAccountNamespace = instance.Namespace();
                if (serviceAccountNamespace != instance.Namespace())
                    throw new RetryException($"Instance {instance.Namespace()}/{instance.Name()} could not deploy: ServiceAccount must be in same namespace as Instance.");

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

                // no secret remaining, but we need one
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

                // we have a secret at this point, and it is owned by us, we can ensure the login information is set to defaults
                if (serviceAccount.IsOwnedByEntity(instance))
                {
                    ApplyDeploymentResource(instance, deployment, "service-account", serviceAccount);
                    serviceAccount = await Kube.UpdateAsync(serviceAccount, cancellationToken);
                }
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
        async Task<V1StatefulSet?> ReconcileDeploymentStatefulSetAsync(V1Instance instance, V1InstanceDeploymentSpec? deployment, V1Secret? adminSecret, V1ServiceAccount? serviceAccount, V1Service? service, CancellationToken cancellationToken)
        {
            var statefulSet = await GetRelatedObject<V1StatefulSet>(instance, "stateful-set", cancellationToken);

            // no deployment, we have an existing stateful set owned by us, delete
            if (deployment is null && statefulSet is not null && statefulSet.IsOwnedByEntity(instance))
            {
                await Kube.DeleteAsync(statefulSet, cancellationToken);
                statefulSet = null;
            }

            // we have deployment
            if (deployment is not null)
            {
                if (adminSecret is null)
                    throw new InvalidOperationException("AdminSecret missing.");
                if (serviceAccount is null)
                    throw new InvalidOperationException("ServiceAccount missing.");
                if (service is null)
                    throw new InvalidOperationException("Service missing.");

                var statefulSetName = LoginSecretOwnership.StatefulSetName(instance);
                var statefulSetNamespace = instance.Namespace();
                if (statefulSetNamespace != instance.Namespace())
                    throw new RetryException($"Instance {instance.Namespace()}/{instance.Name()} could not deploy: StatefulSet must be in same namespace as Instance.");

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
                statefulSet = await Kube.UpdateAsync(statefulSet, cancellationToken);
            }

            return statefulSet;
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
        V1StatefulSet ApplyDeploymentStatefulSet(V1Instance instance, V1InstanceDeploymentSpec deployment, V1StatefulSet statefulSet, V1Secret adminSecret, V1ServiceAccount serviceAccount, V1Service service)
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

            template.Spec.Containers ??= new List<V1Container>();
            var container = template.Spec.Containers.FirstOrDefault(i => i.Name == "seq");
            if (container is null)
                template.Spec.Containers.Add(container = new V1Container() { Name = "seq" });

            container.Image = deployment.Image ?? Options.DefaultImage;
            container.ImagePullPolicy = deployment.ImagePullPolicy ?? "IfNotPresent";

            container.Env ??= new List<V1EnvVar>();
            container.Env.Clear();
            container.Env.Add(new V1EnvVar() { Name = "ACCEPT_EULA", Value = "Y" });
            container.Env.Add(new V1EnvVar() { Name = "SEQ_API_CANONICALURI", Value = $"http://{service.Name()}.{service.Namespace()}.svc.cluster.local:80/" });
            container.Env.Add(new V1EnvVar() { Name = "SEQ_API_LISTENURIS", Value = "http://localhost:80,http://localhost:5341" });
            container.Env.Add(new V1EnvVar() { Name = "SEQ_FIRSTRUN_ADMINUSERNAME", ValueFrom = new V1EnvVarSource() { SecretKeyRef = new V1SecretKeySelector() { Key = "username", Name = adminSecret.Name(), Optional = false } } });

            adminSecret.StringData ??= new Dictionary<string, string>();
            adminSecret.Data ??= new Dictionary<string, byte[]>();
            if (adminSecret.StringData.TryGetValue("firstRun", out var firstRun))
                container.Env.Add(new V1EnvVar() { Name = "SEQ_FIRSTRUN_ADMINPASSWORDHASH", Value = CalculatePasswordHash(instance, firstRun) });
            else if (adminSecret.Data.TryGetValue("firstRun", out var firstRunBuf))
                container.Env.Add(new V1EnvVar() { Name = "SEQ_FIRSTRUN_ADMINPASSWORDHASH", Value = CalculatePasswordHash(instance, Encoding.UTF8.GetString(firstRunBuf)) });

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
            container.Ports.Add(new V1ContainerPort() { ContainerPort = 5341, Name = "ingestion", Protocol = "TCP" });
            container.Ports.Add(new V1ContainerPort() { ContainerPort = 80, Name = "ui", Protocol = "TCP" });

            container.SecurityContext = new V1SecurityContext() { RunAsUser = 0, Capabilities = new V1Capabilities() { Add = ["NET_BIND_SERVICE"] } };

            container.VolumeMounts ??= new List<V1VolumeMount>(0);
            container.VolumeMounts.Clear();
            container.VolumeMounts.Add(new V1VolumeMount() { MountPath = "/data", Name = LoginSecretOwnership.DataVolumeClaimTemplateName });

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
        /// Reconciles the service with the deployment state.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<V1Service?> ReconcileDeploymentServiceAsync(V1Instance instance, V1InstanceDeploymentSpec? deployment, CancellationToken cancellationToken)
        {
            var service = await GetRelatedObject<V1Service>(instance, "service", cancellationToken);

            // no deployment, we have an existing service owned by us, delete
            if (deployment is null && service is not null && service.IsOwnedByEntity(instance))
            {
                await Kube.DeleteAsync(service, cancellationToken);
                service = null;
            }

            // we have deployment
            if (deployment is not null)
            {
                var serviceName = deployment.Service?.Name ?? instance.Name();
                var serviceNamespace = instance.Namespace();
                if (serviceNamespace != instance.Namespace())
                    throw new RetryException($"Instance {instance.Namespace()}/{instance.Name()} could not deploy: Service must be in same namespace as Instance.");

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
                service = await Kube.UpdateAsync(service, cancellationToken);
            }

            return service;
        }

        /// <summary>
        /// Applies the given deployment information to the specified Service.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="deployment"></param>
        /// <param name="service"></param>
        V1Service ApplyDeploymentService(V1Instance instance, V1InstanceDeploymentSpec deployment, V1Service service)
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

            var port = new V1ServicePort() { Port = deployment.Service?.Port ?? 80, Name = "http" };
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
        public override Task<ReconciliationResult<V1Instance>> DeletedAsync(V1Instance entity, CancellationToken cancellationToken)
        {
            Logger.LogWarning("Unsupported operation deleting entity {Entity}.", entity);
            return Task.FromResult(ReconciliationResult<V1Instance>.Success(entity));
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

            return (T?)setting.Value ?? default;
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
            info.NewUserRoleIds = (await GetSettingValueAsync<string>(api, SettingName.NewUserRoleIds, cancellationToken))?.Split(",");
            info.NewUserShowSignalIds = (await GetSettingValueAsync<string>(api, SettingName.NewUserShowSignalIds, cancellationToken))?.Split(",");
            info.NewUserShowQueryIds = (await GetSettingValueAsync<string>(api, SettingName.NewUserShowQueryIds, cancellationToken))?.Split(",");
            info.NewUserShowDashboardIds = (await GetSettingValueAsync<string>(api, SettingName.NewUserShowDashboardIds, cancellationToken))?.Split(",");
            info.RequireApiKeyForWritingEvents = await GetSettingValueAsync<bool>(api, SettingName.RequireApiKeyForWritingEvents, cancellationToken);
            info.RawEventMaximumContentLength = await GetSettingValueAsync<long>(api, SettingName.RawEventMaximumContentLength, cancellationToken);
            info.RawPayloadMaximumContentLength = await GetSettingValueAsync<long>(api, SettingName.RawPayloadMaximumContentLength, cancellationToken);
            info.TargetReplicaCount = await GetSettingValueAsync<long>(api, SettingName.TargetReplicaCount, cancellationToken);
            info.ThemeStyles = await GetSettingValueAsync<string>(api, SettingName.ThemeStyles, cancellationToken);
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
            if (await GetSettingValueAsync<bool?>(api, SettingName.IsAuthenticationEnabled, cancellationToken) == true)
            {
                switch (await GetSettingValueAsync<string>(api, SettingName.AuthenticationProvider, cancellationToken))
                {
                    case null:
                        info.Local = new V1InstanceConfAuthenticationSpec.LocalAuth();
                        break;
                    case "Active Directory":
                        info.ActiveDirectory = new V1InstanceConfAuthenticationSpec.ActiveDirectoryAuth();
                        info.ActiveDirectory.AutomaticAccessADGroup = await GetSettingValueAsync<string>(api, SettingName.AutomaticAccessADGroup, cancellationToken);
                        info.AutomaticallyProvisionAuthenticatedUsers = await GetSettingValueAsync<bool>(api, SettingName.AutomaticallyProvisionAuthenticatedUsers, cancellationToken);
                        break;
                    case "Microsoft Entra ID":
                        info.Entra = new V1InstanceConfAuthenticationSpec.EntraAuth();
                        info.Entra.Authority = await GetSettingValueAsync<string>(api, SettingName.EntraIDAuthority, cancellationToken);
                        info.Entra.TenantId = await GetSettingValueAsync<string>(api, SettingName.EntraIDTenantId, cancellationToken);
                        info.Entra.ClientId = await GetSettingValueAsync<string>(api, SettingName.EntraIDClientId, cancellationToken);
                        info.Entra.ClientKey = await GetSettingValueAsync<string>(api, SettingName.EntraIDClientKey, cancellationToken);
                        info.AutomaticallyProvisionAuthenticatedUsers = await GetSettingValueAsync<bool>(api, SettingName.AutomaticallyProvisionAuthenticatedUsers, cancellationToken);
                        return;
                    case "OpenID Connect":
                        info.Oidc = new V1InstanceConfAuthenticationSpec.OidcAuth();
                        info.Oidc.Authority = await GetSettingValueAsync<string>(api, SettingName.OpenIdConnectAuthority, cancellationToken);
                        info.Oidc.ClientId = await GetSettingValueAsync<string>(api, SettingName.OpenIdConnectClientId, cancellationToken);
                        info.Oidc.ClientSecret = await GetSettingValueAsync<string>(api, SettingName.OpenIdConnectClientSecret, cancellationToken);
                        info.Oidc.Scopes = await GetSettingValueAsync<string[]>(api, SettingName.OpenIdConnectScopes, cancellationToken);
                        info.Oidc.MetadataAddress = await GetSettingValueAsync<string>(api, SettingName.OpenIdConnectMetadataAddress, cancellationToken);
                        info.AutomaticallyProvisionAuthenticatedUsers = await GetSettingValueAsync<bool>(api, SettingName.AutomaticallyProvisionAuthenticatedUsers, cancellationToken);
                        break;
                }
            }
        }

        /// <summary>
        /// Resolves a secret setting given either in plain text or as a reference to a Secret in the Instance's namespace.
        /// Returns <c>null</c> when neither is given, or the referenced Secret is optional and missing.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="name"></param>
        /// <param name="value"></param>
        /// <param name="valueRef"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<string?> ResolveSecretSettingAsync(V1Instance instance, string name, string? value, V1SecretKeySelector? valueRef, CancellationToken cancellationToken)
        {
            if (value is not null && valueRef is not null)
                throw new InvalidOperationException($"{EntityTypeName} {instance.Namespace()}/{instance.Name()} is invalid: set only one of {name} and {name}Ref.");

            if (valueRef is null)
                return value;

            return await Lookup.ResolveSecretKeySelectorAsync(valueRef, instance.Namespace(), cancellationToken) is { } buf ? Encoding.UTF8.GetString(buf) : null;
        }

        /// <summary>
        /// Value shown in status in place of a secret setting that is set.
        /// </summary>
        internal const string RedactedValue = "<set>";

        /// <summary>
        /// Replaces the secret settings read back from Seq with <see cref="RedactedValue"/>, so that status shows whether
        /// they are set without exposing them to anyone who can read the Instance.
        /// </summary>
        /// <param name="info"></param>
        /// <returns></returns>
        internal static V1InstanceInfo RedactSecrets(V1InstanceInfo info)
        {
            if (info.Auth?.Entra is { ClientKey: { Length: > 0 } } entra)
                entra.ClientKey = RedactedValue;

            if (info.Auth?.Oidc is { ClientSecret: { Length: > 0 } } oidc)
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

                //if (conf.NewUserPreferences is long newUserPreferences)
                //    if (info == null ||  info.NewUserPreferences != newUserPreferences)
                //        await PutSettingValueAsync(instance, api, SettingName.NewUserPreferences, newUserPreferences, cancellationToken);

                //if (conf.NewUserRoleIds is long newUserRoleIds)
                //    if (info == null ||  info.NewUserRoleIds != newUserRoleIds)
                //        await PutSettingValueAsync(instance, api, SettingName.NewUserRoleIds, newUserRoleIds, cancellationToken);

                //if (conf.NewUserShowSignalIds is long newUserShowSignalIds)
                //    if (info == null ||  info.NewUserShowSignalIds != newUserShowSignalIds)
                //        await PutSettingValueAsync(instance, api, SettingName.NewUserShowSignalIds, newUserShowSignalIds, cancellationToken);

                //if (conf.NewUserShowQueryIds is long newUserShowQueryIds)
                //    if (info == null ||  info.NewUserShowQueryIds != newUserShowQueryIds)
                //        await PutSettingValueAsync(instance, api, SettingName.NewUserShowQueryIds, newUserShowQueryIds, cancellationToken);

                //if (conf.NewUserShowDashboardIds is long newUserShowDashboardIds)
                //    if (info == null ||  info.NewUserShowDashboardIds != newUserShowDashboardIds)
                //        await PutSettingValueAsync(instance, api, SettingName.NewUserShowDashboardIds, newUserShowDashboardIds, cancellationToken);

                if (conf.RequireApiKeyForWritingEvents is bool requireApiKeyForWritingEvents)
                    if (info == null || info.RequireApiKeyForWritingEvents != requireApiKeyForWritingEvents)
                        await PutSettingValueAsync(instance, api, SettingName.RequireApiKeyForWritingEvents, requireApiKeyForWritingEvents, cancellationToken);

                if (conf.RawEventMaximumContentLength is long rawEventMaximumContentLength)
                    if (info == null || info.RawEventMaximumContentLength != rawEventMaximumContentLength)
                        await PutSettingValueAsync(instance, api, SettingName.RawEventMaximumContentLength, rawEventMaximumContentLength, cancellationToken);

                if (conf.RawPayloadMaximumContentLength is long rawPayloadMaximumContentLength)
                    if (info == null || info.RawPayloadMaximumContentLength != rawPayloadMaximumContentLength)
                        await PutSettingValueAsync(instance, api, SettingName.RawPayloadMaximumContentLength, rawPayloadMaximumContentLength, cancellationToken);

                if (conf.TargetReplicaCount is long targetReplicaCount)
                    if (info == null || info.TargetReplicaCount != targetReplicaCount)
                        await PutSettingValueAsync(instance, api, SettingName.TargetReplicaCount, targetReplicaCount, cancellationToken);

                if (conf.ThemeStyles is string themeStyles)
                    if (info == null || info.ThemeStyles != themeStyles)
                        await PutSettingValueAsync(instance, api, SettingName.ThemeStyles, themeStyles, cancellationToken);

                if (conf.License is { } license)
                {
                    var changed = false;
                    var current = await api.Licenses.FindCurrentAsync(cancellationToken);
                    if (current is null)
                        throw new InvalidOperationException($"{EntityTypeName} {instance.Namespace()}:{instance.Name()} failed to retrieve License: null.");

                    if (license is { SecretKeyRef: { } secretKeyRef })
                    {
                        var secret = await Lookup.ResolveSecretKeySelectorAsync(secretKeyRef, instance.Namespace(), cancellationToken);
                        if (secret is not null)
                        {
                            var text = Encoding.UTF8.GetString(secret);
                            if (current.LicenseText != text)
                            {
                                Logger.LogDebug("{EntityTypeName} {EntityNamespace}/{EntityName} license text changed, updating.", EntityTypeName, instance.Namespace(), instance.Name());
                                current.LicenseText = text;
                                changed = true;
                            }
                        }
                    }

                    if (license.AutomaticallyRefresh is bool automaticallyRefresh)
                    {
                        Logger.LogDebug("{EntityTypeName} {EntityNamespace}/{EntityName} AutomaticallyRefresh changed, updating.", EntityTypeName, instance.Namespace(), instance.Name());
                        current.AutomaticallyRefresh = automaticallyRefresh;
                        changed = true;
                    }

                    if (changed)
                        await api.Licenses.UpdateAsync(current, cancellationToken);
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
            if (conf.Local is { } local)
            {
                // only apply if existing authentication mode is not local
                if (info is null or { Local: null })
                {
                    await PutSettingValueAsync(instance, api, SettingName.IsAuthenticationEnabled, true, cancellationToken);
                    await PutSettingValueAsync<string>(instance, api, SettingName.AuthenticationProvider, null, cancellationToken);
                }

                return;
            }

            if (conf.ActiveDirectory is { } activeDirectory)
            {
                if (info is null or { ActiveDirectory: null })
                {
                    await PutSettingValueAsync(instance, api, SettingName.IsAuthenticationEnabled, true, cancellationToken);
                    await PutSettingValueAsync(instance, api, SettingName.AuthenticationProvider, "Active Directory", cancellationToken);
                }

                if (activeDirectory.AutomaticAccessADGroup is not null)
                    if (info?.ActiveDirectory?.AutomaticAccessADGroup != activeDirectory.AutomaticAccessADGroup)
                        await PutSettingValueAsync(instance, api, SettingName.AutomaticAccessADGroup, activeDirectory.AutomaticAccessADGroup, cancellationToken);

                if (conf.AutomaticallyProvisionAuthenticatedUsers is not null)
                    if (info?.AutomaticallyProvisionAuthenticatedUsers != conf.AutomaticallyProvisionAuthenticatedUsers)
                        await PutSettingValueAsync(instance, api, SettingName.AutomaticallyProvisionAuthenticatedUsers, conf.AutomaticallyProvisionAuthenticatedUsers, cancellationToken);

                return;
            }

            if (conf.Entra is { } entra)
            {
                if (info is null or { Entra: null })
                {
                    await PutSettingValueAsync(instance, api, SettingName.IsAuthenticationEnabled, true, cancellationToken);
                    await PutSettingValueAsync(instance, api, SettingName.AuthenticationProvider, "Microsoft Entra ID", cancellationToken);
                }

                if (entra.Authority is not null)
                    if (info?.Entra?.Authority != entra.Authority)
                        await PutSettingValueAsync(instance, api, SettingName.EntraIDAuthority, entra.Authority, cancellationToken);

                if (entra.TenantId is not null)
                    if (info?.Entra?.TenantId != entra.TenantId)
                        await PutSettingValueAsync(instance, api, SettingName.EntraIDTenantId, entra.TenantId, cancellationToken);

                if (entra.ClientId is not null)
                    if (info?.Entra?.ClientId != entra.ClientId)
                        await PutSettingValueAsync(instance, api, SettingName.EntraIDClientId, entra.ClientId, cancellationToken);

                if (await ResolveSecretSettingAsync(instance, "entra.clientKey", entra.ClientKey, entra.ClientKeyRef, cancellationToken) is { } clientKey)
                    if (info?.Entra?.ClientKey != clientKey)
                        await PutSettingValueAsync(instance, api, SettingName.EntraIDClientKey, clientKey, cancellationToken);

                if (conf.AutomaticallyProvisionAuthenticatedUsers is not null)
                    if (info?.AutomaticallyProvisionAuthenticatedUsers != conf.AutomaticallyProvisionAuthenticatedUsers)
                        await PutSettingValueAsync(instance, api, SettingName.AutomaticallyProvisionAuthenticatedUsers, conf.AutomaticallyProvisionAuthenticatedUsers, cancellationToken);

                return;
            }

            if (conf.Oidc is { } oidc)
            {
                if (info is null or { Oidc: null })
                {
                    await PutSettingValueAsync(instance, api, SettingName.IsAuthenticationEnabled, true, cancellationToken);
                    await PutSettingValueAsync(instance, api, SettingName.AuthenticationProvider, "OpenID Connect", cancellationToken);
                }

                if (oidc.Authority is not null)
                    if (info?.Oidc?.Authority != oidc.Authority)
                        await PutSettingValueAsync(instance, api, SettingName.OpenIdConnectAuthority, oidc.Authority, cancellationToken);

                if (oidc.ClientId is not null)
                    if (info?.Oidc?.ClientId != oidc.ClientId)
                        await PutSettingValueAsync(instance, api, SettingName.OpenIdConnectClientId, oidc.ClientId, cancellationToken);

                if (await ResolveSecretSettingAsync(instance, "oidc.clientSecret", oidc.ClientSecret, oidc.ClientSecretRef, cancellationToken) is { } clientSecret)
                    if (info?.Oidc?.ClientSecret != clientSecret)
                        await PutSettingValueAsync(instance, api, SettingName.OpenIdConnectClientSecret, clientSecret, cancellationToken);

                if (oidc.MetadataAddress is not null)
                    if (info?.Oidc?.MetadataAddress != oidc.MetadataAddress)
                        await PutSettingValueAsync(instance, api, SettingName.OpenIdConnectMetadataAddress, oidc.MetadataAddress, cancellationToken);

                if (oidc.Scopes is not null)
                    if (SetEqual(info?.Oidc?.Scopes, oidc.Scopes) == false)
                        await PutSettingValueAsync(instance, api, SettingName.OpenIdConnectScopes, oidc.Scopes, cancellationToken);

                if (conf.AutomaticallyProvisionAuthenticatedUsers is not null)
                    if (info?.AutomaticallyProvisionAuthenticatedUsers != conf.AutomaticallyProvisionAuthenticatedUsers)
                        await PutSettingValueAsync(instance, api, SettingName.AutomaticallyProvisionAuthenticatedUsers, conf.AutomaticallyProvisionAuthenticatedUsers, cancellationToken);

                return;
            }

            // disable authentication if previously enabled
            if (info is null or { Local: not null } or { ActiveDirectory: not null } or { Entra: not null } or { Oidc: not null })
                await PutSettingValueAsync(instance, api, SettingName.IsAuthenticationEnabled, false, cancellationToken);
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

            if (a is not null && b is null)
                return false;

            if (a is null && b is not null)
                return false;

            return a.ToHashSet().SetEquals(b.ToHashSet());
        }

    }

}
