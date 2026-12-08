using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// A chart on a dashboard, as Seq holds it.
    /// </summary>
    public class V1DashboardChartInfo
    {

        /// <summary>
        /// The ID Seq gave the chart.
        /// </summary>
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; set; }

        /// <summary>
        /// A friendly, human-readable title for the chart.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// A short summary of what the chart shows.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// The signals limiting the events the chart considers, in Seq's notation: <c>,</c> is an intersection and
        /// <c>~</c> a union.
        /// </summary>
        [JsonPropertyName("signalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SignalExpression { get; set; }

        /// <summary>
        /// The queries plotted on the chart.
        /// </summary>
        [JsonPropertyName("queries")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1DashboardChartQueryInfo>? Queries { get; set; }

        /// <summary>
        /// The size of the chart on the dashboard.
        /// </summary>
        [JsonPropertyName("displayStyle")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DashboardChartDisplayStyle? DisplayStyle { get; set; }

    }

}
