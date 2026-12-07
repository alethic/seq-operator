using System;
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
using Seq.Api.Model.Feeds;

namespace Alethic.Seq.Operator.NuGetFeeds
{

    /// <summary>
    /// Reconciles <see cref="V1NuGetFeed"/> resources with NuGet feeds in the Seq instance each one references: creates
    /// the feed or adopts the one Seq already has at the same location, applies the configuration to it, mirrors it in
    /// the status, and deletes it from Seq when the resource is deleted.
    /// </summary>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1NuGetFeed), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1NuGetFeedController :
        V1InstanceEntityController<V1NuGetFeed, V1NuGetFeedSpec, V1NuGetFeedStatus, NuGetFeedConf, NuGetFeedInfo>,
        IEntityController<V1NuGetFeed>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="kube"></param>
        /// <param name="cache"></param>
        /// <param name="lookup"></param>
        /// <param name="options"></param>
        /// <param name="logger"></param>
        public V1NuGetFeedController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1NuGetFeedController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "NuGetFeed";

        /// <inheritdoc />
        protected override Task<bool> CanAttachFromAsync(V1Instance instance, V1NuGetFeed entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.NuGetFeeds?.Attach, cancellationToken);

        /// <inheritdoc />
        protected override Task<bool> CanCreateFromAsync(V1Instance instance, V1NuGetFeed entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.NuGetFeeds?.Create, cancellationToken);

        /// <summary>
        /// Returns whether two feed locations are the same, ignoring case and a trailing slash.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        internal static bool IsSameLocation(string? a, string? b)
        {
            return a is not null && b is not null && string.Equals(a.TrimEnd('/'), b.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
        }

        /// <inheritdoc />
        protected override async Task<string?> FindAsync(V1NuGetFeed entity, SeqConnection api, V1NuGetFeedSpec spec, string defaultNamespace, CancellationToken cancellationToken)
        {
            // a feed is known by its location: adopt the one Seq already has rather than add a second
            if (spec.Conf?.Location is not { } location)
                return null;

            var feeds = await api.Feeds.ListAsync(cancellationToken);
            return feeds.FirstOrDefault(i => IsSameLocation(i.Location, location))?.Id;
        }

        /// <inheritdoc />
        protected override async Task<NuGetFeedInfo?> GetAsync(V1NuGetFeed entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.Feeds.FindAsync(id, cancellationToken));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override Task<string?> ValidateUpdateAsync(V1Instance instance, V1NuGetFeed entity, NuGetFeedConf? conf, CancellationToken cancellationToken)
        {
            return Task.FromResult(conf?.Validate());
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateCreateAsync(V1Instance instance, V1NuGetFeed entity, NuGetFeedConf? conf, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(conf?.Name))
                return "name is required to create a feed";

            if (string.IsNullOrWhiteSpace(conf.Location))
                return "location is required to create a feed";

            return await base.ValidateCreateAsync(instance, entity, conf, cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1NuGetFeed entity, SeqConnection api, NuGetFeedConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            var data = await api.Feeds.TemplateAsync(cancellationToken);

            var (password, hash) = await ResolvePasswordAsync(entity, conf, cancellationToken);
            if (conf is not null)
                ApplyToApi(data, conf, password, hash is not null);

            Logger.LogInformation("{EntityTypeName} creating NuGet feed in Seq.", EntityTypeName);
            var self = await api.Feeds.AddAsync(data, cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully created NuGet feed in Seq with id: {Id}", EntityTypeName, self.Id);

            entity.Status.LastAppliedHash = hash;
            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1NuGetFeed entity, SeqConnection api, string id, NuGetFeedInfo? info, NuGetFeedConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null)
                return;

            var (password, hash) = await ResolvePasswordAsync(entity, conf, cancellationToken);
            var data = await api.Feeds.FindAsync(id, cancellationToken);
            if (ApplyToApi(data, conf, password, hash is not null && hash != entity.Status.LastAppliedHash))
            {
                Logger.LogInformation("{EntityTypeName} updating NuGet feed in Seq with id: {Id}", EntityTypeName, id);
                await api.Feeds.UpdateAsync(data, cancellationToken);
                Logger.LogInformation("{EntityTypeName} successfully updated NuGet feed in Seq with id: {Id}", EntityTypeName, id);
            }

            if (hash is not null)
                entity.Status.LastAppliedHash = hash;
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} deleting NuGet feed from Seq with ID: {Id} (reason: Kubernetes entity deleted)", EntityTypeName, id);
            await api.Feeds.RemoveAsync(await api.Feeds.FindAsync(id, cancellationToken), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully deleted NuGet feed from Seq with ID: {Id}", EntityTypeName, id);
        }

        /// <summary>
        /// Reads the password the configuration gives, with a hash of where it was read from, or two <c>null</c>s if it
        /// gives none.
        /// </summary>
        /// <param name="entity"></param>
        /// <param name="conf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<(string? Password, string? Hash)> ResolvePasswordAsync(V1NuGetFeed entity, NuGetFeedConf? conf, CancellationToken cancellationToken)
        {
            if (conf?.PasswordRef is not { } passwordRef)
                return (null, null);

            var (value, resourceVersion) = await Lookup.ResolveSecretKeyAsync(passwordRef, entity.Namespace(), cancellationToken);
            return (value, AppSettingValues.Hash([$"password<-{passwordRef.Name}/{passwordRef.Key}@{resourceVersion}"]));
        }

        /// <summary>
        /// Translates a <see cref="NuGetFeedEntity"/> to a <see cref="NuGetFeedInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static NuGetFeedInfo ToInfo(NuGetFeedEntity source) => new NuGetFeedInfo()
        {
            Name = source.Name,
            Location = source.Location,
            Username = string.IsNullOrEmpty(source.Username) ? null : source.Username,
        };

        /// <summary>
        /// Applies <paramref name="conf"/> to <paramref name="target"/>, and returns whether anything changed. Fields the
        /// configuration leaves out are left as they are. Seq never returns the password, so it is sent only when
        /// <paramref name="sendPassword"/> says it has changed since it was last sent.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <param name="password"></param>
        /// <param name="sendPassword"></param>
        /// <returns></returns>
        internal static bool ApplyToApi(NuGetFeedEntity target, NuGetFeedConf conf, string? password, bool sendPassword)
        {
            var changed = false;

            if (conf.Name is not null && target.Name != conf.Name)
            {
                target.Name = conf.Name;
                changed = true;
            }

            // a location that differs only in case or a trailing slash is the same feed, and Seq's form is kept: the
            // feed may have been adopted by it
            if (conf.Location is not null && IsSameLocation(target.Location, conf.Location) == false)
            {
                target.Location = conf.Location;
                changed = true;
            }

            if (conf.Username is not null && (target.Username ?? "") != conf.Username)
            {
                target.Username = conf.Username;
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
