using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.MetricsViews
{

    /// <summary>
    /// A metric pinned in a metrics view, with how it is shown. Fields left out keep their value in Seq, as long as the
    /// pinned metric in the same position is of the same metric.
    /// </summary>
    public class V1MetricsViewPinnedMetric
    {

        /// <summary>
        /// The metric. Required.
        /// </summary>
        [JsonPropertyName("metric")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1MetricsViewMetric? Metric { get; set; }

        /// <summary>
        /// The expressions the metric is grouped by.
        /// </summary>
        [JsonPropertyName("groupKeyExpressions")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? GroupKeyExpressions { get; set; }

        /// <summary>
        /// The part of the metric's condition that does not group it.
        /// </summary>
        [JsonPropertyName("nonGroupingCondition")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? NonGroupingCondition { get; set; }

        /// <summary>
        /// Whether the y-axis uses logarithmic tick intervals.
        /// </summary>
        [JsonPropertyName("useLogarithmicScale")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? UseLogarithmicScale { get; set; }

        /// <summary>
        /// Whether the y-axis starts from zero.
        /// </summary>
        [JsonPropertyName("showZero")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? ShowZero { get; set; }

        /// <summary>
        /// The aggregate shown when the metric is aggregated by time interval: <c>Total</c>, <c>Sum</c>,
        /// <c>BucketSum</c>, <c>Min</c>, <c>Mean</c>, <c>Max</c> or <c>Percentiles</c>.
        /// </summary>
        [JsonPropertyName("aggregationPreference")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1MetricAggregationPreference? AggregationPreference { get; set; }

        /// <summary>
        /// Filters applied to the samples shown.
        /// </summary>
        [JsonPropertyName("displayExpressionFilters")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1DescriptiveFilter>? DisplayExpressionFilters { get; set; }

        /// <summary>
        /// Further keys the chart groups its series by.
        /// </summary>
        [JsonPropertyName("displayGroupKeyExpressions")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? DisplayGroupKeyExpressions { get; set; }

        /// <summary>
        /// Dimension filters applied to the samples shown.
        /// </summary>
        [JsonPropertyName("displayDimensionFilters")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1MetricsDimensionFilter>? DisplayDimensionFilters { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the pinned metric, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="path">Where the pinned metric is in the spec, for the message.</param>
        /// <returns></returns>
        internal string? Validate(string path)
        {
            if (string.IsNullOrWhiteSpace(Metric?.Accessor))
                return $"{path}.metric.accessor is required";

            // part of what identifies the metric: Seq would otherwise pin one of no kind, which matches no samples
            if (string.IsNullOrWhiteSpace(Metric.Kind))
                return $"{path}.metric.kind is required";

            if (DescriptiveFilters.Validate(DisplayExpressionFilters, $"{path}.displayExpressionFilters") is string filterMessage)
                return filterMessage;

            if (V1MetricsDimensionFilter.Validate(DisplayDimensionFilters, $"{path}.displayDimensionFilters") is string dimensionMessage)
                return dimensionMessage;

            return null;
        }

    }

}
