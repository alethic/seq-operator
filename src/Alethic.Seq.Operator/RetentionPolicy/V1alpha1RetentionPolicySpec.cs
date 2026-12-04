using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.RetentionPolicy
{

    public class V1alpha1RetentionPolicySpec : V1alpha1InstanceEntitySpec<RetentionPolicyConf>
    {

        [JsonPropertyName("instanceRef")]
        [Required]
        public V1alpha1InstanceReference? InstanceRef { get; set; }

        [JsonPropertyName("conf")]
        [Required]
        public RetentionPolicyConf? Conf { get; set; }

        /// <summary>
        /// Configuration applied only when the operator creates the object. Merged beneath <see cref="Conf"/>, which wins where both
        /// specify a value. Never reapplied on update, so these values may be changed in Seq afterwards.
        /// </summary>
        [JsonPropertyName("init")]
        public RetentionPolicyConf? Init { get; set; }

    }

}
