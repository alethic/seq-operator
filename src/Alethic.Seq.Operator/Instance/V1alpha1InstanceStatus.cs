using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceStatus"/>, frozen as released.
    /// The observed state of an Instance.
    /// </summary>
    public class V1alpha1InstanceStatus
    {

        /// <summary>
        /// Information about the associated deployment.
        /// </summary>
        [JsonPropertyName("deployment")]
        public V1alpha1InstanceDeploymentStatus? Deployment { get; set; }

        /// <summary>
        /// The settings of the Seq instance, as last read from Seq.
        /// </summary>
        [JsonPropertyName("info")]
        public V1alpha1InstanceInfo? Info { get; set; }

        /// <summary>
        /// The conditions of the Instance, such as <c>Ready</c> and <c>Healthy</c>.
        /// </summary>
        [JsonPropertyName("conditions")]
        public IList<V1alpha1EntityCondition> Conditions { get; set; } = new List<V1alpha1EntityCondition>();

    }

}
