using System.Text.Json.Serialization;

using k8s.Models;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceDeploymentStatus"/>, frozen as released.
    /// Describes the objects the operator deployed for an instance of Seq, and how it reaches that Seq.
    /// </summary>
    public class V1alpha1InstanceDeploymentStatus
    {

        /// <summary>
        /// The address of the deployed Seq, through its Service.
        /// </summary>
        [JsonPropertyName("endpoint")]
        public string? Endpoint { get; set; }

        /// <summary>
        /// The Secret holding the admin login of the deployed Seq.
        /// </summary>
        [JsonPropertyName("loginSecretRef")]
        public V1SecretReference? LoginSecretRef { get; set; }

        /// <summary>
        /// The Secret holding the token of the API key the operator uses with the deployed Seq.
        /// </summary>
        [JsonPropertyName("tokenSecretRef")]
        public V1SecretReference? TokenSecretRef { get; set; }

    }

}
