using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.RetentionPolicy
{

    /// <summary>
    /// The spec of a <see cref="V1RetentionPolicy"/>: the Seq instance the policy is in, and the settings to write to
    /// it.
    /// </summary>
    public class V1RetentionPolicySpec : V1InstanceEntitySpec<V1RetentionPolicyConf>
    {

        /// <inheritdoc />
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("conf")]
        [Required]
        public V1RetentionPolicyConf? Conf { get; set; }

    }

}
