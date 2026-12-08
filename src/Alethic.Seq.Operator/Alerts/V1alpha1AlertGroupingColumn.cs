using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1AlertGroupingColumn"/>, frozen as released.
    /// A grouping an alert applies to the events, in addition to the time grouping.
    /// </summary>
    public class V1alpha1AlertGroupingColumn
    {

        /// <summary>
        /// An optional label for the grouping.
        /// </summary>
        [JsonPropertyName("label")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Label { get; set; }

        /// <summary>
        /// The expression the events are grouped by. Required.
        /// </summary>
        [JsonPropertyName("value")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Value { get; set; }

        /// <summary>
        /// If <c>true</c>, values that differ only in case fall in the same group. <c>false</c> if not set.
        /// </summary>
        [JsonPropertyName("caseInsensitive")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? CaseInsensitive { get; set; }

    }

}
