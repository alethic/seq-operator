using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// A chart on a dashboard. A field left out keeps the value of the chart in Seq this one takes the place of, or
    /// Seq's default for a new chart.
    /// </summary>
    public class V1DashboardChart
    {

        /// <summary>
        /// A friendly, human-readable title for the chart. Required: it is how the chart is matched to the one Seq
        /// has.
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
        /// The signals limiting the events the chart considers, on top of the dashboard's. <c>{}</c> means no signals.
        /// </summary>
        [JsonPropertyName("signalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SignalExpression? SignalExpression { get; set; }

        /// <summary>
        /// The queries plotted on the chart. Seq's charts mostly support a single query.
        /// </summary>
        [JsonPropertyName("queries")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1DashboardChartQuery>? Queries { get; set; }

        /// <summary>
        /// The size of the chart on the dashboard.
        /// </summary>
        [JsonPropertyName("displayStyle")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DashboardChartDisplayStyle? DisplayStyle { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the chart, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="path">Where the chart is in the spec, for the message.</param>
        /// <returns></returns>
        internal string? Validate(string path)
        {
            if (string.IsNullOrWhiteSpace(Title))
                return $"{path}.title is required";

            if (SignalExpression?.Validate($"{path}.signalExpression") is string signalMessage)
                return signalMessage;

            if (DisplayStyle?.Validate($"{path}.displayStyle") is string displayMessage)
                return displayMessage;

            if (Queries is not null)
            {
                for (var i = 0; i < Queries.Count; i++)
                {
                    if (Queries[i] is not { } query)
                        return $"{path}.queries[{i}] is empty";

                    if (query.Validate($"{path}.queries[{i}]") is string queryMessage)
                        return queryMessage;
                }
            }

            return null;
        }

    }

}
