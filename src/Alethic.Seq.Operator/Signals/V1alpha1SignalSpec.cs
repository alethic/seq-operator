using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Signals
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1SignalSpec"/>, frozen as released.
    /// The spec of a <see cref="V1Signal"/>: the Seq instance the signal is in, and the settings to write to it.
    /// </summary>
    public class V1alpha1SignalSpec
    {

        /// <summary>
        /// The Instance whose Seq holds the object.
        /// </summary>
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1alpha1InstanceReference? InstanceRef { get; set; }

        /// <summary>
        /// Configuration to be applied to the entity.
        /// </summary>
        [JsonPropertyName("conf")]
        [Required]
        public V1alpha1SignalConf? Conf { get; set; }

    }

}
