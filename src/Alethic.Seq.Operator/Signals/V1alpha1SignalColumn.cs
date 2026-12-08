using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Signals
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1SignalColumn"/>, frozen as released.
    /// An expression shown as a column when the signal is selected in the Seq events screen.
    /// </summary>
    public class V1alpha1SignalColumn
    {

        /// <summary>
        /// The expression to show as a column.
        /// </summary>
        [JsonPropertyName("expression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Expression { get; set; }

    }

}
