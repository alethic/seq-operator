using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Apps
{

    /// <summary>
    /// The spec of a <see cref="V1App"/>: the Seq instance the app is in, and the settings to write to it.
    /// </summary>
    public class V1AppSpec : V1InstanceEntitySpec<V1AppConf>
    {

        /// <inheritdoc />
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("conf")]
        [Required]
        public V1AppConf? Conf { get; set; }

    }

}
