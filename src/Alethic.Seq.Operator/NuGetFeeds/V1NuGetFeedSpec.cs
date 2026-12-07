using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.NuGetFeeds
{

    /// <summary>
    /// The spec of a <see cref="V1NuGetFeed"/>: the Seq instance the feed is in, and the settings to write to it.
    /// </summary>
    public class V1NuGetFeedSpec : V1InstanceEntitySpec<NuGetFeedConf>
    {

        /// <inheritdoc />
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("conf")]
        [Required]
        public NuGetFeedConf? Conf { get; set; }

    }

}
