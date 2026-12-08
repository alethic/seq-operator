using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Apps
{

    /// <summary>
    /// The app as Seq holds it, mirrored in the status of an App resource.
    /// </summary>
    public class V1AppInfo
    {

        /// <summary>
        /// The friendly name of the app.
        /// </summary>
        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Name { get; set; }

        /// <summary>
        /// A long-form description of the app, if it has one.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// The ID of the NuGet package of the app, such as <c>Seq.App.EmailPlus</c>.
        /// </summary>
        [JsonPropertyName("packageId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PackageId { get; set; }

        /// <summary>
        /// The version of the package installed.
        /// </summary>
        [JsonPropertyName("version")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Version { get; set; }

        /// <summary>
        /// The ID of the NuGet feed in Seq the package was installed from, such as <c>nugetfeed-1</c>.
        /// </summary>
        [JsonPropertyName("feedId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? FeedId { get; set; }

        /// <summary>
        /// Whether the feed has a newer version of the package.
        /// </summary>
        [JsonPropertyName("updateAvailable")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? UpdateAvailable { get; set; }

        /// <summary>
        /// Whether the app is an input, which brings events into Seq rather than acting on them.
        /// </summary>
        [JsonPropertyName("isInput")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsInput { get; set; }

        /// <summary>
        /// Whether instances of the app may process their own diagnostic events.
        /// </summary>
        [JsonPropertyName("allowReprocessing")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? AllowReprocessing { get; set; }

        /// <summary>
        /// The settings the app defines, which its instances set.
        /// </summary>
        [JsonPropertyName("availableSettings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1AppSettingDefinition>? AvailableSettings { get; set; }

    }

}
