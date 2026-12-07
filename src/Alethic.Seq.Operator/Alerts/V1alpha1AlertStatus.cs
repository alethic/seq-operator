using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// The status of a <c>v1alpha1</c> Alert resource: the counterpart of <see cref="V1AlertStatus"/>.
    /// </summary>
    /// <remarks>
    /// Frozen as v1alpha1 was released: never change it. v1 has grown since; the conversion webhook converts between
    /// the two.
    /// </remarks>
    public class V1alpha1AlertStatus : V1InstanceEntityStatus<V1alpha1AlertInfo>
    {

        /// <summary>
        /// The ID of the alert in Seq, set once the operator has created or found it.
        /// </summary>
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <summary>
        /// The alert as Seq last reported it.
        /// </summary>
        [JsonPropertyName("info")]
        public V1alpha1AlertInfo? Info { get; set; }

        /// <summary>
        /// The conditions of the resource: <c>Ready</c> and <c>Healthy</c>.
        /// </summary>
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
