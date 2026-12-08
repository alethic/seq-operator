using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.AppInstances
{

    /// <summary>
    /// The spec of a <see cref="V1AppInstance"/>: the Seq instance the app instance is in, and the settings to write to
    /// it.
    /// </summary>
    public class V1AppInstanceSpec : V1InstanceEntitySpec<V1AppInstanceConf>
    {

        /// <inheritdoc />
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("conf")]
        [Required]
        public V1AppInstanceConf? Conf { get; set; }

    }

}
