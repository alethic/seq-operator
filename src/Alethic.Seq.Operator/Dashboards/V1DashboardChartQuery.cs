using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// A query plotted on a chart. A field left out keeps the value of the query in the same position of the chart in
    /// Seq this one's chart takes the place of, or Seq's default for a new query.
    /// </summary>
    public class V1DashboardChartQuery
    {

        /// <summary>
        /// What the query reads: <c>Stream</c>, the log events and trace spans, or <c>Series</c>, the metrics. Seq's
        /// default is <c>Stream</c>.
        /// </summary>
        [JsonPropertyName("dataSource")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DataSource? DataSource { get; set; }

        /// <summary>
        /// Lateral joins applied to the data source, such as to <c>unnest(@Resource)</c>.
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
        /// An optional where clause limiting the events the query considers. An empty string clears it.
        /// </summary>
        [JsonPropertyName("where")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Where { get; set; }

        /// <summary>
        /// The signals limiting the events the query considers, on top of the chart's and dashboard's. <c>{}</c> means
        /// no signals.
        /// </summary>
        [JsonPropertyName("signalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SignalExpression? SignalExpression { get; set; }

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
        /// An optional having clause limiting which groups are shown. Not supported by every display type. An empty
        /// string clears it.
        /// </summary>
        [JsonPropertyName("having")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Having { get; set; }

        /// <summary>
        /// The ordering of the results, such as <c>count desc</c>. Not supported by every display type.
        /// </summary>
        [JsonPropertyName("orderBy")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? OrderBy { get; set; }

        /// <summary>
        /// The most rows the query returns. <c>0</c> clears it, leaving the limit to Seq.
        /// </summary>
        [JsonPropertyName("limit")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Limit { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the query, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="path">Where the query is in the spec, for the message.</param>
        /// <returns></returns>
        internal string? Validate(string path)
        {
            if (V1Join.Validate(Joins, $"{path}.joins") is string joinMessage)
                return joinMessage;

            if (Measurements is not null)
            {
                for (var i = 0; i < Measurements.Count; i++)
                {
                    if (string.IsNullOrWhiteSpace(Measurements[i]?.Value))
                        return $"{path}.measurements[{i}] has no value";

                    if (string.IsNullOrWhiteSpace(Measurements[i]!.Label))
                        return $"{path}.measurements[{i}] has no label";
                }
            }

            if (SignalExpression?.Validate($"{path}.signalExpression") is string signalMessage)
                return signalMessage;

            if (GroupBy is not null)
                for (var i = 0; i < GroupBy.Count; i++)
                    if (string.IsNullOrWhiteSpace(GroupBy[i]))
                        return $"{path}.groupBy[{i}] is empty";

            if (OrderBy is not null)
                for (var i = 0; i < OrderBy.Count; i++)
                    if (string.IsNullOrWhiteSpace(OrderBy[i]))
                        return $"{path}.orderBy[{i}] is empty";

            if (Limit is < 0)
                return $"{path}.limit cannot be negative";

            return null;
        }

    }

}
