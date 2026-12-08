using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Signals
{

    /// <summary>
    /// The spec of a <see cref="V1Signal"/>: the Seq instance the signal is in, and the settings to write to it.
    /// </summary>
    public class V1SignalSpec : V1InstanceEntitySpec<V1SignalConf>
    {

        /// <inheritdoc />
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("conf")]
        [Required]
        public V1SignalConf? Conf { get; set; }

    }

}
