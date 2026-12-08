using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// The dashboard as Seq holds it, mirrored in the status of a Dashboard resource.
    /// </summary>
    public class V1DashboardInfo
    {

        /// <summary>
        /// A friendly, human-readable title for the dashboard.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// The ID of the Seq user the dashboard belongs to, or <c>null</c> if it is shared. Dashboards the operator
        /// creates are shared.
        /// </summary>
        [JsonPropertyName("ownerId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? OwnerId { get; set; }

        /// <summary>
        /// If <c>true</c>, the dashboard can only be modified by users with the Project permission.
        /// </summary>
        [JsonPropertyName("protected")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Protected { get; set; }

        /// <summary>
        /// The signals limiting the events every chart considers, in Seq's notation: <c>,</c> is an intersection and
        /// <c>~</c> a union.
        /// </summary>
        [JsonPropertyName("signalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SignalExpression { get; set; }

        /// <summary>
        /// The charts on the dashboard, in order.
        /// </summary>
        [JsonPropertyName("charts")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1DashboardChartInfo>? Charts { get; set; }

    }

}
