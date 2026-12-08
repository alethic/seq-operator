using System.Collections.Generic;
using System.Text.Json.Serialization;

using k8s.Models;

namespace Alethic.Seq.Operator.ApiKey
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1ApiKeyStatus"/>, frozen as released.
    /// The status of a <see cref="V1ApiKey"/>: the ID of the key in Seq, the secret holding its token, what Seq holds
    /// for it, and the conditions of the resource.
    /// </summary>
    public class V1alpha1ApiKeyStatus
    {

        /// <summary>
        /// The ID Seq gave the object, once it has been created or adopted.
        /// </summary>
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <summary>
        /// The secret holding the Seq endpoint and the token of the API key, which the operator writes to only if it
        /// owns it.
        /// </summary>
        [JsonPropertyName("secretRef")]
        public V1SecretReference? SecretRef { get; set; }

        /// <summary>
        /// The object as Seq last reported it.
        /// </summary>
        [JsonPropertyName("info")]
        public V1alpha1ApiKeyInfo? Info { get; set; }

        /// <summary>
        /// The conditions the operator last observed for the resource.
        /// </summary>
        [JsonPropertyName("conditions")]
        public IList<V1alpha1EntityCondition> Conditions { get; set; } = new List<V1alpha1EntityCondition>();

    }

}
