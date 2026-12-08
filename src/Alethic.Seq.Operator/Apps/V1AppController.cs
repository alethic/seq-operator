using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.NuGetFeeds;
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
using Seq.Api.Model.Apps;

namespace Alethic.Seq.Operator.Apps
{

    /// <summary>
    /// Reconciles <see cref="V1App"/> resources with apps in the Seq instance each one references: installs the package
    /// from its feed, updates it to the version the configuration asks for, mirrors the app in the status, and
    /// uninstalls it from Seq when the resource is deleted.
    /// </summary>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1App), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1NuGetFeed), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1AppController :
        V1InstanceEntityController<V1App, V1AppSpec, V1AppStatus, AppConf, AppInfo>,
        IEntityController<V1App>
    {

        /// <summary>
        /// The location of the nuget.org feed Seq has from the start, which packages come from when no feed is given.
        /// </summary>
        internal const string NuGetOrgLocation = "https://api.nuget.org/v3/index.json";

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="kube"></param>
        /// <param name="cache"></param>
        /// <param name="lookup"></param>
        /// <param name="options"></param>
        /// <param name="logger"></param>
        public V1AppController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1AppController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "App";

        /// <inheritdoc />
        protected override Task<bool> CanAttachFromAsync(V1Instance instance, V1App entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.Apps?.Attach, cancellationToken);

        /// <inheritdoc />
        protected override Task<bool> CanCreateFromAsync(V1Instance instance, V1App entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.Apps?.Create, cancellationToken);

        /// <inheritdoc />
        protected override async Task<AppInfo?> GetAsync(V1App entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.Apps.FindAsync(id, cancellationToken));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override Task<string?> ValidateUpdateAsync(V1Instance instance, V1App entity, AppConf? conf, CancellationToken cancellationToken)
        {
            return Task.FromResult(conf is null ? "version is required" : conf.Validate());
        }

        /// <inheritdoc />
        protected override async Task<string?> ValidateCreateAsync(V1Instance instance, V1App entity, AppConf? conf, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(conf?.PackageId))
                return "packageId is required to install an app";

            return await base.ValidateCreateAsync(instance, entity, conf, cancellationToken);
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1App entity, SeqConnection api, AppConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is not { PackageId: { } packageId, Version: { } version })
                throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: packageId and version are required to install an app.");

            var feedId = await ResolveFeedIdAsync(instance, entity, api, conf, cancellationToken);

            Logger.LogInformation("{EntityTypeName} installing {PackageId} {Version} in Seq from feed {FeedId}.", EntityTypeName, packageId, version, feedId);
            var self = await api.Apps.InstallPackageAsync(feedId, packageId, version, cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully installed app in Seq with id: {Id}", EntityTypeName, self.Id);
            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1App entity, SeqConnection api, string id, AppInfo? info, AppConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            if (conf is null)
                return;

            var data = await api.Apps.FindAsync(id, cancellationToken);
            var feedId = await ResolveFeedIdAsync(instance, entity, api, conf, cancellationToken);

            if (GetUpdate(data, conf, feedId) is { } version)
            {
                Logger.LogInformation("{EntityTypeName} updating app in Seq with id {Id} from {OldVersion} to {Version}.", EntityTypeName, id, data.Package?.Version, version);
                await api.Apps.UpdatePackageAsync(data, version, false, cancellationToken);
                Logger.LogInformation("{EntityTypeName} successfully updated app in Seq with id: {Id}", EntityTypeName, id);
            }
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} uninstalling app from Seq with ID: {Id} (reason: Kubernetes entity deleted)", EntityTypeName, id);
            await api.Apps.RemoveAsync(await api.Apps.FindAsync(id, cancellationToken), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully uninstalled app from Seq with ID: {Id}", EntityTypeName, id);
        }

        /// <summary>
        /// Resolves the feed the configuration installs from to its ID in Seq.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="entity"></param>
        /// <param name="api"></param>
        /// <param name="conf"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        async Task<string> ResolveFeedIdAsync(V1Instance instance, V1App entity, SeqConnection api, AppConf conf, CancellationToken cancellationToken)
        {
            if (conf.FeedId is { } feedId)
                return feedId;

            if (conf.FeedRef is { } feedRef)
                return await ResolveReferenceIdAsync<V1NuGetFeed>(instance, entity, "NuGetFeed", feedRef, i => i.Spec.InstanceRef, i => i.Status?.Id, cancellationToken);

            var feeds = await api.Feeds.ListAsync(cancellationToken);
            return feeds.FirstOrDefault(i => V1NuGetFeedController.IsSameLocation(i.Location, NuGetOrgLocation))?.Id
                ?? throw new InvalidOperationException($"{EntityTypeName} {entity.Namespace()}/{entity.Name()} is invalid: it gives no feed, and Seq has no feed at {NuGetOrgLocation} to use instead.");
        }

        /// <summary>
        /// Returns the version to update the installed app to, or <c>null</c> if it is the version the configuration
        /// asks for. Throws if the configuration asks for a different package or feed, which an installed app cannot
        /// change.
        /// </summary>
        /// <param name="data"></param>
        /// <param name="conf"></param>
        /// <param name="feedId"></param>
        /// <returns></returns>
        internal static string? GetUpdate(AppEntity data, AppConf conf, string feedId)
        {
            var package = data.Package ?? new AppPackagePart();

            if (conf.PackageId is { } packageId && string.Equals(package.PackageId, packageId, StringComparison.OrdinalIgnoreCase) == false)
                throw new InvalidOperationException($"App {data.Id} is package {package.PackageId}, and cannot become {packageId}; delete the App and create it again to change its package.");

            if (string.IsNullOrEmpty(package.NuGetFeedId) == false && package.NuGetFeedId != feedId)
                throw new InvalidOperationException($"App {data.Id} was installed from feed {package.NuGetFeedId}, and cannot move to feed {feedId}; delete the App and create it again to change its feed.");

            if (conf.Version is { } version && IsSameVersion(package.Version, version) == false)
                return version;

            return null;
        }

        /// <summary>
        /// Returns whether two NuGet package versions name the same version, as NuGet compares them: ignoring build
        /// metadata and the case of the pre-release label, with missing parts of the version number zero and leading
        /// zeros dropped, so <c>1.0</c>, <c>1.0.0</c>, <c>1.00.0.0</c> and <c>1.0.0+abc</c> are all the same.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        internal static bool IsSameVersion(string? a, string? b)
        {
            if (a is null || b is null)
                return a == b;

            return NormalizeVersion(a) == NormalizeVersion(b);
        }

        /// <summary>
        /// Returns <paramref name="version"/> in a form two versions NuGet treats as the same share; see
        /// <see cref="IsSameVersion"/>. A version that does not parse is only trimmed and lower-cased.
        /// </summary>
        /// <param name="version"></param>
        /// <returns></returns>
        static string NormalizeVersion(string version)
        {
            var text = version.Trim();
            var plus = text.IndexOf('+');
            if (plus >= 0)
                text = text[..plus];

            var dash = text.IndexOf('-');
            var release = dash >= 0 ? text[..dash] : text;
            var label = dash >= 0 ? text[dash..] : "";

            var parts = release.Split('.');
            if (parts.Length is < 1 or > 4)
                return text.ToLowerInvariant();

            var numbers = new long[4];
            for (var i = 0; i < parts.Length; i++)
                if (long.TryParse(parts[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out numbers[i]) == false)
                    return text.ToLowerInvariant();

            return string.Join('.', numbers) + label.ToLowerInvariant();
        }

        /// <summary>
        /// Translates an <see cref="AppEntity"/> to an <see cref="AppInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static AppInfo ToInfo(AppEntity source) => new AppInfo()
        {
            Name = source.Name,
            Description = string.IsNullOrEmpty(source.Description) ? null : source.Description,
            PackageId = source.Package?.PackageId,
            Version = source.Package?.Version,
            FeedId = source.Package?.NuGetFeedId,
            UpdateAvailable = source.Package?.UpdateAvailable,
            IsInput = source.IsInput,
            AllowReprocessing = source.AllowReprocessing,
            AvailableSettings = source.AvailableSettings?.Select(i => new AppSettingDefinition()
            {
                Name = i.Name,
                DisplayName = i.DisplayName,
                Type = i.Type,
                IsOptional = i.IsOptional,
                HelpText = string.IsNullOrEmpty(i.HelpText) ? null : i.HelpText,
                Syntax = string.IsNullOrEmpty(i.Syntax) ? null : i.Syntax,
                AllowedValues = i.AllowedValues?.Select(v => new AppSettingAllowedValue() { Value = v.Value, Description = v.Description }).ToList(),
            }).ToList(),
        };

    }

}
