using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.Signals
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1SignalInfo"/>, frozen as released.
    /// The signal as Seq holds it, mirrored in the status of a Signal resource.
    /// </summary>
    public class V1alpha1SignalInfo
    {

        /// <summary>
        /// The friendly, human-readable title of the signal.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// The long-form description of the signal's purpose and contents.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// The name of the group the signal appears in when <see cref="Grouping"/> is
        /// <see cref="V1alpha1SignalGrouping.Explicit"/>.
        /// </summary>
        [JsonPropertyName("explicitGroupName")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ExplicitGroupName { get; set; }

        /// <summary>
        /// If <c>true</c>, the signal has no backing index.
        /// </summary>
        [JsonPropertyName("isIndexSuppressed")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsIndexSuppressed { get; set; }

        /// <summary>
        /// If <c>true</c>, the signal can only be modified by users with the Project permission.
        /// </summary>
        [JsonPropertyName("isProtected")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsProtected { get; set; }

        /// <summary>
        /// How the signal is grouped in the Seq UI.
        /// </summary>
        [JsonPropertyName("grouping")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1alpha1SignalGrouping? Grouping { get; set; }

        /// <summary>
        /// The filters that, combined with <c>and</c>, identify the events in the signal.
        /// </summary>
        [JsonPropertyName("filters")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1alpha1DescriptiveFilter>? Filters { get; set; }

        /// <summary>
        /// Expressions shown as columns when the signal is selected in the Seq events screen.
        /// </summary>
        [JsonPropertyName("columns")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1alpha1SignalColumn>? Columns { get; set; }

    }

}
