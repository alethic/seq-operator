using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1AlertSelectColumn"/>, frozen as released.
    /// A measurement an alert takes over the events in each time grouping, tested by the alert condition.
    /// </summary>
    public class V1alpha1AlertSelectColumn
    {

        /// <summary>
        /// An optional label for the measurement.
        /// </summary>
        [JsonPropertyName("label")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Label { get; set; }

        /// <summary>
        /// The expression measured, such as <c>count(*)</c>. Required.
        /// </summary>
        [JsonPropertyName("value")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Value { get; set; }

    }

}
