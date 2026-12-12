using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Options;
using Alethic.Seq.Operator.Shared;

using k8s.Models;

using KubeOps.Abstractions.Rbac;
using KubeOps.Abstractions.Reconciliation.Controller;
using KubeOps.KubernetesClient;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Seq.Api;
using Seq.Api.Client;
using Seq.Api.Model.Security;
using Seq.Api.Model.Shared;
using Seq.Api.Model.Users;

namespace Alethic.Seq.Operator.Users
{

    /// <summary>
    /// Reconciles <see cref="V1User"/> resources with users of the Seq instance each one references: creates the user,
    /// applies the configuration to it, deactivates and reactivates it, mirrors it in the status, and deletes it from
    /// Seq when the resource is deleted.
    /// </summary>
    /// <remarks>
    /// A User never adopts a user Seq already has, since deleting the resource would then delete a user it did not
    /// create, such as the administrator the operator itself may sign in as.
    /// </remarks>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1User), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1UserController :
        V1InstanceEntityController<V1User, V1UserSpec, V1UserStatus, V1UserConf, V1UserInfo>,
        IEntityController<V1User>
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
        public V1UserController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1UserController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "User";

        /// <inheritdoc />
        protected override Task<bool> CanCreateFromAsync(V1Instance instance, V1User entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.Users?.Create, cancellationToken);

        /// <inheritdoc />
        protected override async Task<V1UserInfo?> GetAsync(V1User entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.Users.FindAsync(id, cancellationToken));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override Task<string?> ValidateUpdateAsync(V1Instance instance, V1User entity, V1UserConf? conf, CancellationToken cancellationToken)
        {
            return Task.FromResult(conf?.Validate());
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateCreateAsync(V1Instance instance, V1User entity, V1UserConf? conf, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(conf?.Username))
                return "username is required to create a user";

            return await base.ValidateCreateAsync(instance, entity, conf, cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1User entity, SeqConnection api, V1UserConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            // start from the server's defaults, so that whatever the spec leaves out is what Seq would choose
            var data = await api.Users.TemplateAsync(cancellationToken);

            string? hash = null;
            if (conf is not null)
            {
                var roleIds = conf.Roles is { } roles ? await ResolveRolesAsync(api, roles, cancellationToken) : null;
                var (password, passwordHash) = await ResolvePasswordAsync(entity, conf, cancellationToken);
                ApplyToApi(data, conf, roleIds, password, passwordHash is not null, creating: true);
                hash = passwordHash;
            }

            Logger.LogInformation("{EntityTypeName} creating user in Seq.", EntityTypeName);
            var self = await api.Users.AddAsync(data, cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully created user in Seq with id: {Id}", EntityTypeName, self.Id);

            entity.Status.LastAppliedHash = hash;
            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1User entity, SeqConnection api, string id, V1UserInfo? info, V1UserConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null)
                return;

            var roleIds = conf.Roles is { } roles ? await ResolveRolesAsync(api, roles, cancellationToken) : null;
            var (password, hash) = await ResolvePasswordAsync(entity, conf, cancellationToken);
            var data = await api.Users.FindAsync(id, cancellationToken);
            if (ApplyToApi(data, conf, roleIds, password, hash is not null && hash != entity.Status.LastAppliedHash, creating: false))
            {
                Logger.LogInformation("{EntityTypeName} updating user in Seq with id: {Id}", EntityTypeName, id);
                await api.Users.UpdateAsync(data, cancellationToken);
                Logger.LogInformation("{EntityTypeName} successfully updated user in Seq with id: {Id}", EntityTypeName, id);
            }

            if (hash is not null)
                entity.Status.LastAppliedHash = hash;

            // Seq deactivates and reactivates a user through endpoints of their own, which also end their sessions
            if (conf.Deactivated is bool deactivated && data.IsDeactivated != deactivated)
            {
                if (deactivated)
                {
                    Logger.LogInformation("{EntityTypeName} deactivating user in Seq with id: {Id}", EntityTypeName, id);
                    await api.Users.DeactivateAsync(data, cancellationToken);
                }
                else
                {
                    Logger.LogInformation("{EntityTypeName} reactivating user in Seq with id: {Id}", EntityTypeName, id);
                    await api.Users.ReactivateAsync(data, cancellationToken);
                }
            }
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} deleting user from Seq with ID: {Id} (reason: Kubernetes entity deleted)", EntityTypeName, id);
            await api.Users.RemoveAsync(await api.Users.FindAsync(id, cancellationToken), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully deleted user from Seq with ID: {Id}", EntityTypeName, id);
        }

        /// <summary>
        /// Reads the password the configuration gives, with a hash of where it was read from, or two <c>null</c>s if it
        /// gives none.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="conf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<(string? Password, string? Hash)> ResolvePasswordAsync(V1User entity, V1UserConf conf, CancellationToken cancellationToken)
        {
            if (conf.PasswordRef is not { } passwordRef)
                return (null, null);

            var (value, resourceVersion) = await Lookup.ResolveSecretKeyAsync(passwordRef, entity.Namespace(), cancellationToken);
            return (value, AppSettingValues.Hash([$"password<-{passwordRef.Name}/{passwordRef.Key}@{resourceVersion}"]));
        }

        /// <summary>
        /// Finds the IDs of the roles <paramref name="roles"/> names, by ID or title.
        /// </summary>
        /// <param name="api"></param>
        /// <param name="roles"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        static async Task<List<string>> ResolveRolesAsync(SeqConnection api, IList<string> roles, CancellationToken cancellationToken)
        {
            return ResolveRoles(await api.Roles.ListAsync(cancellationToken), roles);
        }

        /// <summary>
        /// Finds the IDs of the roles <paramref name="roles"/> names among <paramref name="available"/>: each by its ID,
        /// or else by its title, ignoring case. Throws if one names none of them.
        /// </summary>
        /// <param name="available"></param>
        /// <param name="roles"></param>
        /// <returns></returns>
        internal static List<string> ResolveRoles(IReadOnlyCollection<RoleEntity> available, IList<string> roles)
        {
            var ids = new List<string>(roles.Count);

            foreach (var role in roles)
            {
                var match = available.FirstOrDefault(i => i.Id == role) ?? available.FirstOrDefault(i => string.Equals(i.Title, role, StringComparison.OrdinalIgnoreCase));
                if (match is null)
                    throw new InvalidOperationException($"Seq has no role '{role}'; it has {string.Join(", ", available.Select(i => $"'{i.Title}' ({i.Id})"))}.");

                if (ids.Contains(match.Id) == false)
                    ids.Add(match.Id);
            }

            return ids;
        }

        /// <summary>
        /// Translates a <see cref="UserEntity"/> to a <see cref="V1UserInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static V1UserInfo ToInfo(UserEntity source) => new V1UserInfo()
        {
            Username = source.Username,
            DisplayName = source.DisplayName,
            EmailAddress = source.EmailAddress,
            RoleIds = source.RoleIds?.Order(StringComparer.Ordinal).ToList() ?? [],
            MustChangePassword = source.MustChangePassword,
            ViewFilter = source.ViewFilter is { } filter ? V1DescriptiveFilter.FromApi(filter) : null,
            Deactivated = source.IsDeactivated,
            AuthenticationProvider = source.AuthenticationProvider,
            AuthenticationProviderUniqueIdentifier = source.AuthenticationProviderUniqueIdentifier,
            ScimExternalId = source.ScimExternalId,
        };

        /// <summary>
        /// Applies <paramref name="conf"/> to <paramref name="target"/>, and returns whether anything changed. Fields the
        /// configuration leaves out are left as they are. <paramref name="roleIds"/> are the resolved
        /// <see cref="V1UserConf.Roles"/>, used only if the configuration sets them. Seq never returns the password, so it
        /// is sent only when <paramref name="sendPassword"/> says it has changed since it was last sent. Seq clears
        /// <see cref="V1UserConf.MustChangePassword"/> once the user changes their password, so it is applied only when the
        /// user is created and along with a password: applied every time, it would make the user change their password
        /// again and again. Deactivation is not applied here: Seq has endpoints of its own for it.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <param name="roleIds"></param>
        /// <param name="password"></param>
        /// <param name="sendPassword"></param>
        /// <param name="creating">Whether <paramref name="target"/> is a new user, about to be created.</param>
        /// <returns></returns>
        internal static bool ApplyToApi(UserEntity target, V1UserConf conf, IReadOnlyCollection<string>? roleIds, string? password, bool sendPassword, bool creating)
        {
            var changed = false;

            if (conf.Username is not null && target.Username != conf.Username)
            {
                target.Username = conf.Username;
                changed = true;
            }

            if (conf.DisplayName is not null && EmptyToNull(target.DisplayName) != EmptyToNull(conf.DisplayName))
            {
                target.DisplayName = EmptyToNull(conf.DisplayName);
                changed = true;
            }

            if (conf.EmailAddress is not null && EmptyToNull(target.EmailAddress) != EmptyToNull(conf.EmailAddress))
            {
                target.EmailAddress = EmptyToNull(conf.EmailAddress);
                changed = true;
            }

            if (conf.Roles is not null)
            {
                if (roleIds is null)
                    throw new ArgumentException("The resolved roles are required when the configuration sets roles.", nameof(roleIds));

                if ((target.RoleIds ?? []).SetEquals(roleIds) == false)
                {
                    target.RoleIds = roleIds.ToHashSet();
                    changed = true;
                }
            }

            if ((creating || sendPassword) && conf.MustChangePassword is bool mustChangePassword && target.MustChangePassword != mustChangePassword)
            {
                target.MustChangePassword = mustChangePassword;
                changed = true;
            }

            if (conf.ViewFilter is { } viewFilter)
            {
                if (string.IsNullOrWhiteSpace(viewFilter.Filter))
                {
                    if (target.ViewFilter is not null)
                    {
                        target.ViewFilter = null;
                        changed = true;
                    }
                }
                else
                {
                    target.ViewFilter ??= new DescriptiveFilterPart();
                    changed |= SeqApiMapping.ApplyToApi(target.ViewFilter, viewFilter);
                }
            }

            if (conf.AuthenticationProvider is not null && EmptyToNull(target.AuthenticationProvider) != EmptyToNull(conf.AuthenticationProvider))
            {
                target.AuthenticationProvider = EmptyToNull(conf.AuthenticationProvider);
                changed = true;
            }

            if (conf.AuthenticationProviderUniqueIdentifier is not null && EmptyToNull(target.AuthenticationProviderUniqueIdentifier) != EmptyToNull(conf.AuthenticationProviderUniqueIdentifier))
            {
                target.AuthenticationProviderUniqueIdentifier = EmptyToNull(conf.AuthenticationProviderUniqueIdentifier);
                changed = true;
            }

            if (sendPassword)
            {
                target.NewPassword = password ?? "";
                changed = true;
            }

            return changed;
        }

    }

}
