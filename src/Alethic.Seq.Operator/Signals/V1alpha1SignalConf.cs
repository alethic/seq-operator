using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.Signals
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1SignalConf"/>, frozen as released.
    /// The signal settings the operator writes to Seq. A field left out is not changed in Seq. A list that is set is
    /// written over the list in Seq item by item, in order; items Seq holds past the end of it are left in place.
    /// </summary>
    public class V1alpha1SignalConf
    {

        /// <summary>
        /// A friendly, human-readable title for the signal.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// An optional long-form description of the signal's purpose and contents.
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
        /// If <c>true</c>, the signal has no backing index. The operator does not write this field to Seq, so setting it
        /// has no effect.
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
