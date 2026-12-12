using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.MetricsViews
{

    /// <summary>
    /// The status of a MetricsView resource.
    /// </summary>
    public class V1MetricsViewStatus : V1InstanceEntityStatus<V1MetricsViewInfo>
    {

        /// <summary>
        /// The ID of the metrics view in Seq, set once the operator has created it.
        /// </summary>
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("server")]
        public string? Server { get; set; }

        /// <summary>
        /// The metrics view as Seq last reported it.
        /// </summary>
        [JsonPropertyName("info")]
        public V1MetricsViewInfo? Info { get; set; }

        /// <summary>
        /// The conditions of the resource: <c>Ready</c> and <c>Healthy</c>.
        /// </summary>
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
