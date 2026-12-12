using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Users
{

    /// <summary>
    /// The spec of a User resource.
    /// </summary>
    public class V1UserSpec : V1InstanceEntitySpec<V1UserConf>
    {

        /// <summary>
        /// The Instance resource for the Seq server the user is in.
        /// </summary>
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <summary>
        /// The user settings the operator writes to Seq.
        /// </summary>
        [JsonPropertyName("conf")]
        [Required]
        public V1UserConf? Conf { get; set; }

    }

}
