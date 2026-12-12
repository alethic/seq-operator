using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.MetricsViews
{

    /// <summary>
    /// The metrics view as Seq holds it, mirrored in the status of a MetricsView resource.
    /// </summary>
    public class V1MetricsViewInfo
    {

        /// <summary>
        /// The title of the view.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// The long-form description of the view.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// The ID of the user who owns the view; not set for a shared view.
        /// </summary>
        [JsonPropertyName("ownerId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? OwnerId { get; set; }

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
        /// The metrics pinned in the view.
        /// </summary>
        [JsonPropertyName("pinnedMetrics")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1MetricsViewPinnedMetric>? PinnedMetrics { get; set; }

    }

}
