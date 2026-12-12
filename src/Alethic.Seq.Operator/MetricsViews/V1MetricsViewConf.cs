using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.MetricsViews
{

    /// <summary>
    /// The metrics view settings the operator writes to Seq. A field left out is not changed in Seq. A list that is set
    /// replaces the list in Seq; an empty list clears it.
    /// </summary>
    public class V1MetricsViewConf
    {

        /// <summary>
        /// A friendly, human-readable title for the view.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// A long-form description of the view. An empty string clears it.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// If <c>true</c>, the view can only be modified by users with the Project permission.
        /// </summary>
        [JsonPropertyName("protected")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Protected { get; set; }

        /// <summary>
        /// Expressions, normally dimension accessors such as <c>service.name</c>, the metrics in the view are
        /// grouped by.
        /// </summary>
        [JsonPropertyName("groupKeyExpressions")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? GroupKeyExpressions { get; set; }

        /// <summary>
        /// Filters restricting the samples the view considers.
        /// </summary>
        [JsonPropertyName("filters")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1DescriptiveFilter>? Filters { get; set; }

        /// <summary>
        /// Dimension filters restricting the samples the view considers.
        /// </summary>
        [JsonPropertyName("dimensionFilters")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1MetricsDimensionFilter>? DimensionFilters { get; set; }

        /// <summary>
        /// The metrics pinned in the view, in order.
        /// </summary>
        [JsonPropertyName("pinnedMetrics")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1MetricsViewPinnedMetric>? PinnedMetrics { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the configuration, or <c>null</c> if there is none. Checks
        /// only what can be checked without Kubernetes or Seq.
        /// </summary>
        /// <returns></returns>
        public string? Validate()
        {
            if (Title is not null && string.IsNullOrWhiteSpace(Title))
                return "title cannot be empty";

            if (GroupKeyExpressions is not null)
                for (var i = 0; i < GroupKeyExpressions.Count; i++)
                    if (string.IsNullOrWhiteSpace(GroupKeyExpressions[i]))
                        return $"groupKeyExpressions[{i}] is empty";

            if (DescriptiveFilters.Validate(Filters, "filters") is string filterMessage)
                return filterMessage;

            if (V1MetricsDimensionFilter.Validate(DimensionFilters, "dimensionFilters") is string dimensionMessage)
                return dimensionMessage;

            if (PinnedMetrics is not null)
            {
                for (var i = 0; i < PinnedMetrics.Count; i++)
                {
                    if (PinnedMetrics[i] is not { } pinned)
                        return $"pinnedMetrics[{i}] is empty";

                    if (pinned.Validate($"pinnedMetrics[{i}]") is string pinnedMessage)
                        return pinnedMessage;
                }
            }

            return null;
        }

    }

}
