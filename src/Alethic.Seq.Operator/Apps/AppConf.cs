using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Apps
{

    /// <summary>
    /// The app settings the operator writes to Seq: the package to install, the version of it, and the feed it comes
    /// from.
    /// </summary>
    public class AppConf
    {

        /// <summary>
        /// The ID of the NuGet package of the app, such as <c>Seq.App.EmailPlus</c>. Cannot change once the app is
        /// installed.
        /// </summary>
        [JsonPropertyName("packageId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PackageId { get; set; }

        /// <summary>
        /// The version of the package to install. Raising it updates the app, and every instance of it.
        /// </summary>
        [JsonPropertyName("version")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Version { get; set; }

        /// <summary>
        /// A NuGetFeed resource to install the package from. Cannot change once the app is installed.
        /// </summary>
        [JsonPropertyName("feedRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1EntityReference? FeedRef { get; set; }

        /// <summary>
        /// The ID of a NuGet feed in Seq to install the package from, such as <c>nugetfeed-1</c>. Cannot change once the
        /// app is installed. With neither this nor <see cref="FeedRef"/>, the package comes from the nuget.org feed Seq
        /// has.
        /// </summary>
        [JsonPropertyName("feedId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? FeedId { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the configuration, or <c>null</c> if there is none. Checks
        /// only what can be checked without Kubernetes or Seq.
        /// </summary>
        /// <returns></returns>
        public string? Validate()
        {
            if (PackageId is not null && string.IsNullOrWhiteSpace(PackageId))
                return "packageId is empty";

            if (string.IsNullOrWhiteSpace(Version))
                return "version is required";

            if (FeedRef is not null && FeedId is not null)
                return "set at most one of feedRef and feedId";

            if (FeedRef is not null && string.IsNullOrWhiteSpace(FeedRef.Name))
                return "feedRef has no name";

            if (FeedId is not null && string.IsNullOrWhiteSpace(FeedId))
                return "feedId is empty";

            return null;
        }

    }

}
