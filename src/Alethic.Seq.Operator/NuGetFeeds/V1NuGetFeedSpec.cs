using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.NuGetFeeds
{

    public class V1NuGetFeedSpec : V1InstanceEntitySpec<NuGetFeedConf>
    {

        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        [JsonPropertyName("conf")]
        [Required]
        public NuGetFeedConf? Conf { get; set; }

    }

}
