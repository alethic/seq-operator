using System.Text.Json.Serialization;

using k8s.Models;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Describes information to authenticate with Seq using an ApiKey.
    /// </summary>
    public class V1InstanceTokenRemoteAuthenticationSpec
    {

        /// <summary>
        /// Secret in the Instance's namespace holding the API key's token in its <c>token</c> key.
        /// </summary>
        [JsonPropertyName("secretRef")]
        [Required]
        public V1SecretReference? SecretRef { get; set; }

    }

}
