using System;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Finalizers;
using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Options;

using k8s;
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

namespace Alethic.Seq.Operator
{

    /// <summary>
    /// Non-generic base of the operator's controllers: holds the services every controller uses.
    /// </summary>
    public abstract class V1Controller
    {

        /// <summary>
        /// The Kubernetes API client, exposed as <see cref="Kube"/>.
        /// </summary>
        readonly IKubernetesClient _kube;

        /// <summary>
        /// The memory cache, exposed as <see cref="Cache"/>.
        /// </summary>
        readonly IMemoryCache _cache;

        /// <summary>
        /// The lookup service, exposed as <see cref="Lookup"/>.
        /// </summary>
        readonly LookupService _lookup;

        /// <summary>
        /// The operator options, whose current value is exposed as <see cref="Options"/>.
        /// </summary>
        readonly IOptions<OperatorOptions> _options;

        /// <summary>
        /// The logger, exposed as <see cref="Logger"/>.
        /// </summary>
        readonly ILogger _logger;

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="kube"></param>
        /// <param name="cache"></param>
        /// <param name="lookup"></param>
        /// <param name="options"></param>
        /// <param name="logger"></param>
        public V1Controller(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger logger)
        {
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _lookup = lookup ?? throw new ArgumentNullException(nameof(lookup));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _kube = kube ?? throw new ArgumentNullException(nameof(kube));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Gets the Kubernetes API client.
        /// </summary>
        protected IKubernetesClient Kube => _kube;

        /// <summary>
        /// Gets a memory cache that can be used for simple values.
        /// </summary>
        protected IMemoryCache Cache => _cache;

        /// <summary>
        /// Gets a service that can be used to lookup various entities.
        /// </summary>
        protected LookupService Lookup => _lookup;

        /// <summary>
        /// Gets the operator options.
        /// </summary>
        protected OperatorOptions Options => _options.Value;

        /// <summary>
        /// Gets the logger.
        /// </summary>
        protected ILogger Logger => _logger;

    }

    /// <summary>
    /// Base of the operator's controllers. Brings the entity's finalizers up to date, keeps its <c>Ready</c> and
    /// <c>Healthy</c> conditions, records a Kubernetes event when it becomes ready or fails in a new way, and schedules
    /// the next reconcile after <see cref="ReconciliationOptions.Interval"/> on success or
    /// <see cref="ReconciliationOptions.RetryInterval"/> on failure. Also opens and caches connections to Seq instances,
    /// by API key token or by login.
    /// </summary>
    /// <typeparam name="TEntity">The resource type.</typeparam>
    /// <typeparam name="TSpec">The type of the resource's spec.</typeparam>
    /// <typeparam name="TStatus">The type of the resource's status.</typeparam>
    /// <typeparam name="TConf">The type of the configuration in the spec that is applied to Seq.</typeparam>
    /// <typeparam name="TInfo">The type of the information read back from Seq and shown in status.</typeparam>
    [EntityRbac(typeof(V1Namespace), Verbs = RbacVerb.List | RbacVerb.Get | RbacVerb.Watch)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.List | RbacVerb.Get | RbacVerb.Watch)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.Create)]
    public abstract class V1Controller<TEntity, TSpec, TStatus, TConf, TInfo> : V1Controller, IEntityController<TEntity>
        where TEntity : IKubernetesObject<V1ObjectMeta>, V1Entity<TSpec, TStatus, TConf, TInfo>
        where TSpec : V1EntitySpec<TConf>
        where TStatus : V1EntityStatus<TInfo>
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
        public V1Controller(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <summary>
        /// Gets the type name of the entity used in messages.
        /// </summary>
        protected abstract string EntityTypeName { get; }

        /// <summary>
        /// Tests that the conncetion is able to retrieve server status.
        /// </summary>
        /// <param name="connection"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<bool> TestConnectionAsync(SeqConnection connection, CancellationToken cancellationToken)
        {
            try
            {
                await connection.Diagnostics.GetServerStatusAsync(cancellationToken);
                return true;
            }
            catch (SeqApiException)
            {
                return false;
            }
        }

        /// <summary>
        /// The outcome of signing in with a login Secret.
        /// </summary>
        /// <param name="Connection">The signed in connection, if signing in succeeded.</param>
        /// <param name="CredentialsRejected">Seq refused every password the Secret holds as invalid, as opposed to
        /// signing in failing for some other reason, such as Seq being unreachable or the Secret incomplete.</param>
        readonly record struct LoginResult(SeqConnection? Connection, bool CredentialsRejected);

        /// <summary>
        /// Returns whether <paramref name="e"/> is Seq refusing a sign-in because the credentials are invalid: a 400
        /// response whose message contains "Invalid", as opposed to Seq failing for some other reason.
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        static bool IsInvalidCredentials(SeqApiException e) =>
            e.StatusCode == HttpStatusCode.BadRequest && e.Message.Contains("Invalid", StringComparison.InvariantCultureIgnoreCase);

        /// <summary>
        /// Creates a new instance connection for the Login authentication method.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="endpoint"></param>
        /// <param name="secretRef"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException"></exception>
        /// <exception cref="RetryException"></exception>
        async Task<SeqConnection?> CreateSeqLoginConnectionAsync(V1Instance instance, string endpoint, V1SecretReference secretRef, CancellationToken cancellationToken)
        {
            return (await LoginAsync(instance, endpoint, secretRef, cancellationToken)).Connection;
        }

        /// <summary>
        /// Signs in to Seq with the login Secret, falling back to its <c>firstRun</c> password and replacing it with
        /// <c>password</c> if that is what Seq accepts.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="endpoint"></param>
        /// <param name="secretRef"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<LoginResult> LoginAsync(V1Instance instance, string endpoint, V1SecretReference secretRef, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(secretRef.Name))
            {
                Logger.LogError("Instance {EntityNamespace}/{EntityName} has no login secret name.", instance.Namespace(), instance.Name());
                return default;
            }

            var secret = await Lookup.ResolveSecretRefAsync(secretRef, instance.Namespace(), cancellationToken);
            if (secret == null)
            {
                Logger.LogError("Instance {EntityNamespace}/{EntityName} has missing login secret.", instance.Namespace(), instance.Name());
                return default;
            }

            if (secret.Data is null || secret.Data.TryGetValue("username", out var usernameBuf) == false)
            {
                Logger.LogError("Instance {EntityNamespace}/{EntityName} has missing login username value on secret.", instance.Namespace(), instance.Name());
                return default;
            }

            if (secret.Data.TryGetValue("password", out var passwordBuf) == false)
            {
                Logger.LogError("Instance {EntityNamespace}/{EntityName} has missing login password value on secret.", instance.Namespace(), instance.Name());
                return default;
            }

            // create connection, disposed unless it is returned signed in
            var connection = LoginConnection.Create(endpoint);
            try
            {
                var result = await SignInAsync(instance, connection, secret.Data, usernameBuf, passwordBuf, cancellationToken);
                if (result.Connection is null)
                    connection.Dispose();

                return result;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Signs <paramref name="connection"/> in with the login Secret's <c>password</c>, falling back to its
        /// <c>firstRun</c> password and replacing it with <c>password</c> if that is what Seq accepts.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="connection"></param>
        /// <param name="data"></param>
        /// <param name="usernameBuf"></param>
        /// <param name="passwordBuf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<LoginResult> SignInAsync(V1Instance instance, SeqConnection connection, System.Collections.Generic.IDictionary<string, byte[]> data, byte[] usernameBuf, byte[] passwordBuf, CancellationToken cancellationToken)
        {
            // initiate login
            try
            {
                var user = await connection.Users.LoginAsync(
                    Encoding.UTF8.GetString(usernameBuf),
                    Encoding.UTF8.GetString(passwordBuf),
                    cancellationToken);
                if (user is null)
                    throw new InvalidOperationException("No user returned.");

                // test that connection is usable
                if (await TestConnectionAsync(connection, cancellationToken) == false)
                {
                    Logger.LogError("Instance {InstanceNamespace}/{InstanceName} was unable to authenticate with password.", instance.Namespace(), instance.Name());
                    return default;
                }
            }
            catch (SeqApiException e) when (IsInvalidCredentials(e))
            {
                // if we cannot authenticate with the primary password, we might have 'firstRun' password available
                // if we authenticate with the firstRun password, we should be sure to change the password to the normal one as soon as we succeed

                if (data.TryGetValue("firstRun", out var firstRunBuf) == false)
                {
                    Logger.LogError(e, "Instance {InstanceNamespace}/{InstanceName} has was unable to authenticate with password, and firstRun was not present.", instance.Namespace(), instance.Name());
                    return new LoginResult(null, true);
                }

                try
                {
                    // try again with the firstRun
                    var user = await connection.Users.LoginAsync(
                        Encoding.UTF8.GetString(usernameBuf),
                        Encoding.UTF8.GetString(firstRunBuf),
                        cancellationToken);
                    if (user is null)
                        throw new InvalidOperationException("No user returned.");

                    // test that connection is usable
                    if (await TestConnectionAsync(connection, cancellationToken) == false)
                    {
                        Logger.LogError("Instance {InstanceNamespace}/{InstanceName} was unable to authenticate with firstRun password.", instance.Namespace(), instance.Name());
                        return default;
                    }

                    try
                    {
                        // attempt to update password
                        user.NewPassword = Encoding.UTF8.GetString(passwordBuf);
                        await connection.Users.UpdateAsync(user, cancellationToken);

                    }
                    catch (SeqApiException e2)
                    {
                        Logger.LogError(e2, "Instance {InstanceNamespace}/{InstanceName} was unable to update password after authenticating with firstRun password.", instance.Namespace(), instance.Name());
                        return default;
                    }
                }
                catch (SeqApiException e2)
                {
                    Logger.LogError(e2, "Instance {InstanceNamespace}/{InstanceName} was unable to authenticate with firstRun password.", instance.Namespace(), instance.Name());
                    return new LoginResult(null, IsInvalidCredentials(e2));
                }
            }

            return new LoginResult(connection, false);
        }

        /// <summary>
        /// Creates a new instance connection for the Login authentication method.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="endpoint"></param>
        /// <param name="loginDef"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException"></exception>
        /// <exception cref="RetryException"></exception>
        async Task<SeqConnection?> CreateSeqLoginConnectionAsync(V1Instance instance, string endpoint, V1InstanceLoginRemoteAuthenticationSpec loginDef, CancellationToken cancellationToken)
        {
            var secretRef = loginDef.SecretRef;
            if (secretRef == null)
            {
                Logger.LogError("Instance {InstanceNamespace}/{InstanceName} has no login authentication secret.", instance.Namespace(), instance.Name());
                return null;
            }

            return await CreateSeqLoginConnectionAsync(instance, endpoint, secretRef, cancellationToken);
        }

        /// <summary>
        /// Creates a new Seq connection for the token authentication method.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="endpoint"></param>
        /// <param name="secretRef"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        /// <exception cref="RetryException"></exception>
        async Task<SeqConnection?> CreateSeqTokenConnectionAsync(V1Instance instance, string endpoint, V1SecretReference secretRef, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(secretRef.Name))
            {
                Logger.LogError("Instance {InstanceNamespace}/{InstanceName} has no secret name.", instance.Namespace(), instance.Name());
                return null;
            }

            var secret = await Lookup.ResolveSecretRefAsync(secretRef, instance.Namespace(), cancellationToken);
            if (secret == null)
            {
                Logger.LogError("Instance {InstanceNamespace}/{InstanceName} has missing secret.", instance.Namespace(), instance.Name());
                return null;
            }

            if (secret.Data is null || secret.Data.TryGetValue("token", out var tokenBuf) == false || tokenBuf.Length == 0)
            {
                Logger.LogError("Instance {InstanceNamespace}/{InstanceName} has missing token value on secret.", instance.Namespace(), instance.Name());
                return null;
            }

            // create connection
            var connection = new SeqConnection(endpoint, Encoding.UTF8.GetString(tokenBuf));

            // test that connection is usable
            bool usable;
            try
            {
                usable = await TestConnectionAsync(connection, cancellationToken);
            }
            catch
            {
                connection.Dispose();
                throw;
            }

            if (usable == false)
            {
                connection.Dispose();
                Logger.LogError("Instance {InstanceNamespace}/{InstanceName} was unable to authenticate with token.", instance.Namespace(), instance.Name());
                return null;
            }

            return connection;
        }

        /// <summary>
        /// Creates a new Seq connection for the ApiKey authentication method.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="endpoint"></param>
        /// <param name="tokenDef"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        /// <exception cref="RetryException"></exception>
        async Task<SeqConnection?> CreateSeqTokenConnectionAsync(V1Instance instance, string endpoint, V1InstanceTokenRemoteAuthenticationSpec tokenDef, CancellationToken cancellationToken)
        {
            var secretRef = tokenDef.SecretRef;
            if (secretRef is null)
            {
                Logger.LogError("Instance {InstanceNamespace}/{InstanceName} has no token authentication secret.", instance.Namespace(), instance.Name());
                return null;
            }

            return await CreateSeqTokenConnectionAsync(instance, endpoint, secretRef, cancellationToken);
        }

        /// <summary>
        /// Creates a new Seq connection for the specified instance.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="remote"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException"></exception>
        async Task<SeqConnection?> CreateSeqConnectionAsync(V1Instance instance, V1InstanceRemoteSpec remote, CancellationToken cancellationToken)
        {
            var endpoint = remote.Endpoint;
            if (string.IsNullOrWhiteSpace(endpoint))
                throw new RetryException($"Instance {instance.Namespace()}/{instance.Name()} has no remote endpoint.");

            if (remote.Authentication is null || remote.Authentication is null || remote.Authentication.Length == 0)
                throw new RetryException($"Instance {instance.Namespace()}/{instance.Name()} has no remote authentication information.");

            // we try the proposed connection items in order to allow firstRun
            foreach (var connectionDef in remote.Authentication)
            {
                // this is a token connection
                if (connectionDef.Token != null)
                {
                    var connection = await CreateSeqTokenConnectionAsync(instance, endpoint, connectionDef.Token, cancellationToken);
                    if (connection is not null)
                        return connection;
                }

                // this is a login connection
                if (connectionDef.Login != null)
                {
                    var connection = await CreateSeqLoginConnectionAsync(instance, endpoint, connectionDef.Login, cancellationToken);
                    if (connection is not null)
                        return connection;
                }
            }

            return null;
        }

        /// <summary>
        /// Gets an active <see cref="SeqConnection"/> for the specified instance.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected async Task<SeqConnection> GetInstanceConnectionAsync(V1Instance instance, CancellationToken cancellationToken)
        {
            return await InstanceConnectionCache.GetOrCreateAsync(Cache, instance, () => CreateInstanceConnectionAsync(instance, cancellationToken), cancellationToken);
        }

        /// <summary>
        /// Creates a new <see cref="SeqConnection"/> for the specified instance: to the remote Seq it names, or else to
        /// the Seq the operator deployed for it.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<SeqConnection> CreateInstanceConnectionAsync(V1Instance instance, CancellationToken cancellationToken)
        {
            // An Instance naming a remote Seq is only ever connected to that Seq. Its status may still describe a
            // deployment made before it named one; falling back to that would manage a Seq the Instance no longer
            // means, silently, whenever the remote one could not be reached.
            if (instance.Spec.Remote is not null)
                return await CreateSeqConnectionAsync(instance, instance.Spec.Remote, cancellationToken)
                    ?? throw new RetryException($"Instance {instance.Namespace()}/{instance.Name()} could not connect to remote Seq {instance.Spec.Remote.Endpoint}.");

            // otherwise, the deployed instance
            if (instance.Status.Deployment is { Endpoint: string endpoint } && string.IsNullOrWhiteSpace(endpoint) == false)
            {
                // override connection to deployed endpoint
                if (instance.Spec.Deployment is { Endpoint: string alternateEndpoint } && string.IsNullOrWhiteSpace(alternateEndpoint) == false)
                    endpoint = alternateEndpoint;

                // a token is available from the deployment
                if (instance.Status.Deployment.TokenSecretRef is { } tokenSecretRef)
                    if (await CreateSeqTokenConnectionAsync(instance, endpoint, tokenSecretRef, cancellationToken) is { } connection)
                        return connection;

                // a login is available from the deployment
                if (instance.Status.Deployment.LoginSecretRef is { } adminSecretRef)
                {
                    var login = await LoginAsync(instance, endpoint, adminSecretRef, cancellationToken);
                    if (login.Connection is { } connection)
                        return connection;

                    // Seq is up and has an admin password, but not one the Secret holds; retrying won't change
                    // that, so say what has happened rather than that no connection could be had
                    if (login.CredentialsRejected)
                        throw new RetryException(LoginSecretOwnership.CredentialsRejectedMessage(instance, adminSecretRef));
                }
            }

            throw new RetryException($"Instance {instance.Namespace()}/{instance.Name()} could not retrieve connection.");
        }

        /// <summary>
        /// Evicts the cached connection for <paramref name="instance"/> if Seq rejected <paramref name="connection"/> as
        /// unauthorized, so the next attempt signs in again rather than reusing it until the cache entry expires.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="connection"></param>
        /// <param name="e"></param>
        protected void EvictIfRejected(V1Instance instance, SeqConnection connection, SeqApiException e)
        {
            if (InstanceConnectionCache.IsRejected(e) && InstanceConnectionCache.Evict(Cache, instance, connection))
                Logger.LogWarning("Instance {InstanceNamespace}/{InstanceName} connection was rejected by Seq ({Message}); signing in again on the next attempt.", instance.Namespace(), instance.Name(), e.Message);
        }

        /// <summary>
        /// Records a Normal Reconcile event with reason Success against the entity.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected async Task ReconcileSuccessAsync(TEntity entity, CancellationToken cancellationToken)
        {
            await Kube.CreateAsync(new Eventsv1Event()
            {
                EventTime = DateTime.Now,
                Metadata = new V1ObjectMeta() { NamespaceProperty = entity.Namespace(), GenerateName = "seq" },
                ReportingController = "seq.k8s.datalust.co/operator",
                ReportingInstance = Dns.GetHostName(),
                Regarding = entity.MakeObjectReference(),
                Action = "Reconcile",
                Type = "Normal",
                Reason = "Success",
            }, cancellationToken);
        }

        /// <summary>
        /// Updates the Reconcile event to a warning.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="reason"></param>
        /// <param name="note"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected async Task ReconcileWarningAsync(TEntity entity, string reason, string note, CancellationToken cancellationToken)
        {
            await Kube.CreateAsync(new Eventsv1Event()
            {
                EventTime = DateTime.Now,
                Metadata = new V1ObjectMeta() { NamespaceProperty = entity.Namespace(), GenerateName = "seq" },
                ReportingController = "seq.k8s.datalust.co/operator",
                ReportingInstance = Dns.GetHostName(),
                Regarding = entity.MakeObjectReference(),
                Action = "Reconcile",
                Type = "Warning",
                Reason = reason,
                Note = note,
            }, cancellationToken);
        }

        /// <summary>
        /// Updates the Deleting event to a warning.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="reason"></param>
        /// <param name="note"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected async Task DeletingWarningAsync(TEntity entity, string reason, string note, CancellationToken cancellationToken)
        {
            await Kube.CreateAsync(new Eventsv1Event()
            {
                EventTime = DateTime.Now,
                Metadata = new V1ObjectMeta() { NamespaceProperty = entity.Namespace(), GenerateName = "seq" },
                ReportingController = "seq.k8s.datalust.co/operator",
                ReportingInstance = Dns.GetHostName(),
                Regarding = entity.MakeObjectReference(),
                Action = "Deleting",
                Type = "Warning",
                Reason = reason,
                Note = note,
            }, cancellationToken);
        }

        /// <summary>
        /// Implement this method to attempt the reconcillation.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="cancellationToken"></param>
        protected abstract Task<TEntity> Reconcile(TEntity entity, CancellationToken cancellationToken);

        /// <summary>
        /// Brings the entity's finalizer list in line with <see cref="EntityFinalizers"/>: the current finalizer is
        /// attached, and any identifier attached by a previous release is removed. Returns the entity as the API
        /// server returned it, so the caller continues with a current resource version.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<TEntity> ReconcileFinalizers(TEntity entity, CancellationToken cancellationToken)
        {
            var changed = false;

            foreach (var retired in EntityFinalizers.Retired<TEntity>())
                if (entity.RemoveFinalizer(retired))
                {
                    Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} removing finalizer {Finalizer} (reason: retired by a previous release).", EntityTypeName, entity.Namespace(), entity.Name(), retired);
                    changed = true;
                }

            if (EntityFinalizers.Current<TEntity>() is string current)
                if (entity.AddFinalizer(current))
                {
                    Logger.LogInformation("{EntityTypeName} {EntityNamespace}/{EntityName} adding finalizer {Finalizer}.", EntityTypeName, entity.Namespace(), entity.Name(), current);
                    changed = true;
                }

            if (changed == false)
                return entity;

            return await Kube.UpdateAsync(entity, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<ReconciliationResult<TEntity>> ReconcileAsync(TEntity entity, CancellationToken cancellationToken)
        {
            try
            {
                // AutoAttachFinalizers is disabled operator-wide, so this is the only place finalizers are attached
                entity = await ReconcileFinalizers(entity, cancellationToken);

                // set initial ready status
                var ready = entity.Status.Conditions.FirstOrDefault(i => i.Type == "Ready");
                if (ready is null)
                {
                    entity.Status.Conditions.Add(ready = new V1EntityCondition() { Type = "Ready", Status = "False" });
                    entity = await Kube.UpdateStatusAsync(entity, cancellationToken);
                }

                // set initial healthy status
                var healthy = entity.Status.Conditions.FirstOrDefault(i => i.Type == "Healthy");
                if (healthy is null)
                {
                    entity.Status.Conditions.Add(healthy = new V1EntityCondition() { Type = "Healthy", Status = "False" });
                    entity = await Kube.UpdateStatusAsync(entity, cancellationToken);
                }

                // does the actual work of reconciling
                entity = await Reconcile(entity, cancellationToken);

                // an event only when the resource becomes ready, not on every periodic reconcile
                if (IsBecomingReady(entity.Status.Conditions.FirstOrDefault(i => i.Type == "Ready")))
                    await ReconcileSuccessAsync(entity, cancellationToken);

                // update conditions
                entity = await UpdateConditionAsync(entity, "Ready", "True", null, null, cancellationToken);
                entity = await UpdateConditionAsync(entity, "Healthy", "True", null, null, cancellationToken);

                // schedule periodic reconciliation to detect external changes (e.g., manual deletion from Seq)
                var interval = Options.Reconciliation.Interval;
                Logger.LogDebug("{EntityTypeName} {Namespace}/{Name} scheduling next reconciliation in {IntervalSeconds}s", EntityTypeName, entity.Namespace(), entity.Name(), interval.TotalSeconds);
                return ReconciliationResult<TEntity>.Success(entity, interval);
            }
            catch (SeqApiException e)
            {
                Logger.LogError("Seq error hit reconciling {EntityTypeName} {EntityNamespace}/{EntityName}: {Message}", EntityTypeName, entity.Namespace(), entity.Name(), e.Message);
                return await RetryAfterFailureAsync(entity, "Reconcile", "Retry", e, cancellationToken);
            }
            catch (RetryException e)
            {
                Logger.LogError("Retry hit reconciling {EntityTypeName} {EntityNamespace}/{EntityName}: {Message}", EntityTypeName, entity.Namespace(), entity.Name(), e.Message);
                return await RetryAfterFailureAsync(entity, "Reconcile", "Retry", e, cancellationToken);
            }
            catch (Exception e)
            {
                Logger.LogError(e, "Unexpected exception reconciling {EntityTypeName} {EntityNamespace}/{EntityName}: {Message}", EntityTypeName, entity.Namespace(), entity.Name(), e.Message);
                return await RetryAfterFailureAsync(entity, "Reconcile", "Error", e, cancellationToken);
            }
        }

        /// <summary>
        /// Reports a failed attempt to reconcile or delete the entity, and returns the result that schedules the next
        /// attempt after <see cref="ReconciliationOptions.RetryInterval"/>.
        /// </summary>
        /// <remarks>
        /// The failure is returned rather than thrown: KubeOps requeues a returned result after the delay it asks for,
        /// every time, but retries a thrown exception only a few times, with a doubling delay, and then drops the entity
        /// until it next changes. A Seq outage must not leave a resource unreconciled, or stuck in <c>Terminating</c>.
        /// </remarks>
        /// <param name="entity"></param>
        /// <param name="action">The event action: <c>Reconcile</c> or <c>Deleting</c>.</param>
        /// <param name="reason">The event reason.</param>
        /// <param name="exception"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected async Task<ReconciliationResult<TEntity>> RetryAfterFailureAsync(TEntity entity, string action, string reason, Exception exception, CancellationToken cancellationToken)
        {
            try
            {
                entity = await ReportFailureAsync(entity, action, reason, exception.Message, cancellationToken);
            }
            catch (Exception e2)
            {
                Logger.LogCritical(e2, "Unexpected exception reporting failure of {EntityTypeName} {EntityNamespace}/{EntityName}.", EntityTypeName, entity.Namespace(), entity.Name());
            }

            var interval = Options.Reconciliation.RetryInterval;
            Logger.LogDebug("{EntityTypeName} {Namespace}/{Name} rescheduling next attempt in {IntervalSeconds}s", EntityTypeName, entity.Namespace(), entity.Name(), interval.TotalSeconds);
            return ReconciliationResult<TEntity>.Failure(entity, exception.Message, exception, interval);
        }

        /// <summary>
        /// Shows a failure in the entity's <c>Ready</c> and <c>Healthy</c> conditions, and records a Warning event for it
        /// only if <c>Ready</c> does not already show the same failure, so one that persists is reported once rather
        /// than on every retry. Returns the entity as last written.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="action"></param>
        /// <param name="reason"></param>
        /// <param name="message"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<TEntity> ReportFailureAsync(TEntity entity, string action, string reason, string message, CancellationToken cancellationToken)
        {
            // the attempt may have written the status before it failed, leaving this copy out of date
            entity = await Kube.GetAsync<TEntity>(entity.Name(), entity.Namespace(), cancellationToken) ?? entity;

            if (IsNewFailure(entity.Status.Conditions.FirstOrDefault(i => i.Type == "Ready"), message))
            {
                if (action == "Deleting")
                    await DeletingWarningAsync(entity, reason, message, cancellationToken);
                else
                    await ReconcileWarningAsync(entity, reason, message, cancellationToken);
            }

            entity = await UpdateConditionAsync(entity, "Ready", "False", message, null, cancellationToken);
            entity = await UpdateConditionAsync(entity, "Healthy", "False", message, null, cancellationToken);
            return entity;
        }

        /// <summary>
        /// Returns whether a successful reconcile changes the <c>Ready</c> condition, last shown as
        /// <paramref name="ready"/>, to <c>True</c>, which is when it is worth an event.
        /// </summary>
        /// <param name="ready"></param>
        /// <returns></returns>
        internal static bool IsBecomingReady(V1EntityCondition? ready)
        {
            return ready?.Status != "True";
        }

        /// <summary>
        /// Returns whether a failure with <paramref name="message"/> is news, given the <c>Ready</c> condition last shown
        /// as <paramref name="ready"/>: whether the condition does not already show that failure.
        /// </summary>
        /// <param name="ready"></param>
        /// <param name="message"></param>
        /// <returns></returns>
        internal static bool IsNewFailure(V1EntityCondition? ready, string message)
        {
            return ready is null || ready.Status != "False" || ready.Error != message;
        }

        /// <inheritdoc />
        public abstract Task<ReconciliationResult<TEntity>> DeletedAsync(TEntity entity, CancellationToken cancellationToken);

        /// <summary>
        /// Updates the specified condition, writing the status only if that changes it.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="type"></param>
        /// <param name="status"></param>
        /// <param name="error"></param>
        /// <param name="message"></param>
        /// <param name="cancellationToken"></param>
        async Task<TEntity> UpdateConditionAsync(TEntity entity, string type, string status, string? error, string? message, CancellationToken cancellationToken)
        {
            var condition = entity.Status.Conditions.FirstOrDefault(i => i.Type == type);
            if (condition is not null && condition.Status == status && condition.Error == error && condition.Message == message)
                return entity;

            if (condition is null)
                entity.Status.Conditions.Add(condition = new V1EntityCondition());

            condition.Type = type;
            condition.Status = status;
            condition.Error = error;
            condition.Message = message;
            return await Kube.UpdateStatusAsync(entity, cancellationToken);
        }

    }

}
