using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.AppInstances
{

    public class V1AppInstanceSpec : V1InstanceEntitySpec<AppInstanceConf>
    {

        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        [JsonPropertyName("conf")]
        [Required]
        public AppInstanceConf? Conf { get; set; }

    }

}
