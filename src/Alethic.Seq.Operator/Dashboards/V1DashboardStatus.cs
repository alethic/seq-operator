using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// The status of a Dashboard resource.
    /// </summary>
    public class V1DashboardStatus : V1InstanceEntityStatus<V1DashboardInfo>
    {

        /// <summary>
        /// The ID of the dashboard in Seq, set once the operator has created it.
        /// </summary>
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("instanceUid")]
        public string? InstanceUid { get; set; }

        /// <summary>
        /// The dashboard as Seq last reported it.
        /// </summary>
        [JsonPropertyName("info")]
        public V1DashboardInfo? Info { get; set; }

        /// <summary>
        /// The conditions of the resource: <c>Ready</c> and <c>Healthy</c>.
        /// </summary>
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
