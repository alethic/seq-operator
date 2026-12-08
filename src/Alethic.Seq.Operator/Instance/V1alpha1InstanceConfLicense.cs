using System.Text.Json.Serialization;

using k8s.Models;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceConfLicense"/>, frozen as released.
    /// The license to apply to Seq.
    /// </summary>
    public class V1alpha1InstanceConfLicense
    {

        /// <summary>
        /// A key of a Secret in the Instance's namespace holding the license text. Applied when it differs from the
        /// license Seq has.
        /// </summary>
        [JsonPropertyName("secretKeyRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SecretKeySelector? SecretKeyRef { get; set; }

        /// <summary>
        /// Whether Seq refreshes the license automatically.
        /// </summary>
        [JsonPropertyName("automaticallyRefresh")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? AutomaticallyRefresh { get; set; }

    }

}
