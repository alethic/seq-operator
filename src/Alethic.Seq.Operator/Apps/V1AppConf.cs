using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Apps
{

    /// <summary>
    /// The app settings the operator writes to Seq: the package to install, the version of it, and the feed it comes
    /// from.
    /// </summary>
    public class V1AppConf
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
        /// The feed to install the package from: a NuGetFeed resource, or a NuGet feed in Seq by its ID, such as
        /// <c>nugetfeed-1</c>. Without it, the package comes from the nuget.org feed Seq has. Cannot change once the app
        /// is installed.
        /// </summary>
        [JsonPropertyName("feedRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1EntityReference? FeedRef { get; set; }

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

            if (FeedRef?.Validate("feedRef") is string referenceMessage)
                return referenceMessage;

            return null;
        }

    }

}
