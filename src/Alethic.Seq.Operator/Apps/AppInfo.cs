using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Apps
{

    public class AppInfo
    {

        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Name { get; set; }

        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        [JsonPropertyName("packageId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PackageId { get; set; }

        [JsonPropertyName("version")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Version { get; set; }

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

        [JsonPropertyName("allowReprocessing")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? AllowReprocessing { get; set; }

        /// <summary>
        /// The settings the app defines, which its instances set.
        /// </summary>
        [JsonPropertyName("availableSettings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<AppSettingDefinition>? AvailableSettings { get; set; }

    }

}
