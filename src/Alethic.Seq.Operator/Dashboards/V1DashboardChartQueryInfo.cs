using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// A query plotted on a chart, as Seq holds it.
    /// </summary>
    public class V1DashboardChartQueryInfo
    {

        /// <summary>
        /// The ID Seq gave the query.
        /// </summary>
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; set; }

        /// <summary>
        /// What the query reads: <c>Stream</c>, the log events and trace spans, or <c>Series</c>, the metrics.
        /// </summary>
        [JsonPropertyName("dataSource")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DataSource? DataSource { get; set; }

        /// <summary>
        /// Lateral joins applied to the data source.
        /// </summary>
        [JsonPropertyName("joins")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1Join>? Joins { get; set; }

        /// <summary>
        /// The measurements the query takes: the columns it selects.
        /// </summary>
        [JsonPropertyName("measurements")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1DashboardChartMeasurement>? Measurements { get; set; }

        /// <summary>
        /// An optional where clause limiting the events the query considers.
        /// </summary>
        [JsonPropertyName("where")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Where { get; set; }

        /// <summary>
        /// The signals limiting the events the query considers, in Seq's notation: <c>,</c> is an intersection and
        /// <c>~</c> a union.
        /// </summary>
        [JsonPropertyName("signalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SignalExpression { get; set; }

        /// <summary>
        /// The expressions the results are grouped by.
        /// </summary>
        [JsonPropertyName("groupBy")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? GroupBy { get; set; }

        /// <summary>
        /// How the measurements are drawn.
        /// </summary>
        [JsonPropertyName("displayStyle")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DashboardMeasurementDisplayStyle? DisplayStyle { get; set; }

        /// <summary>
        /// An optional having clause limiting which groups are shown.
        /// </summary>
        [JsonPropertyName("having")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Having { get; set; }

        /// <summary>
        /// The ordering of the results.
        /// </summary>
        [JsonPropertyName("orderBy")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? OrderBy { get; set; }

        /// <summary>
        /// The most rows the query returns, or not set if Seq decides.
        /// </summary>
        [JsonPropertyName("limit")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Limit { get; set; }

    }

}
