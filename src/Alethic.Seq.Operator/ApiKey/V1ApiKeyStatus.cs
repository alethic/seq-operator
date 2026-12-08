using System.Collections.Generic;
using System.Text.Json.Serialization;

using k8s.Models;

namespace Alethic.Seq.Operator.ApiKey
{

    /// <summary>
    /// The status of a <see cref="V1ApiKey"/>: the ID of the key in Seq, the secret holding its token, what Seq holds
    /// for it, and the conditions of the resource.
    /// </summary>
    public class V1ApiKeyStatus : V1InstanceEntityStatus<V1ApiKeyInfo>
    {

        /// <inheritdoc />
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("instanceUid")]
        public string? InstanceUid { get; set; }

        /// <summary>
        /// The secret holding the Seq endpoint and the token of the API key, which the operator writes to only if it
        /// owns it.
        /// </summary>
        [JsonPropertyName("secretRef")]
        public V1SecretReference? SecretRef { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("info")]
        public V1ApiKeyInfo? Info { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
