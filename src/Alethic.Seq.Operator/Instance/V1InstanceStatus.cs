using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The observed state of an Instance.
    /// </summary>
    public class V1InstanceStatus : V1EntityStatus<V1InstanceInfo>
    {

        /// <summary>
        /// Information about the associated deployment.
        /// </summary>
        [JsonPropertyName("deployment")]
        public V1InstanceDeploymentStatus? Deployment { get; set; }

        /// <summary>
        /// The settings of the Seq instance, as last read from Seq.
        /// </summary>
        [JsonPropertyName("info")]
        public V1InstanceInfo? Info { get; set; }

        /// <summary>
        /// For each write-only value last sent to Seq (the license text, the Entra client key and the OpenID Connect
        /// client secret), a hash of where it was read from and the Seq it was sent to. Seq never returns these values,
        /// so they are compared through this rather than with what Seq holds.
        /// </summary>
        [JsonPropertyName("lastAppliedHashes")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IDictionary<string, string>? LastAppliedHashes { get; set; }

        /// <summary>
        /// The conditions of the Instance, such as <c>Ready</c> and <c>Healthy</c>.
        /// </summary>
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
