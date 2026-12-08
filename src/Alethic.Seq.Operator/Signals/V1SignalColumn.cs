using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Signals
{

    /// <summary>
    /// An expression shown as a column when the signal is selected in the Seq events screen.
    /// </summary>
    public class V1SignalColumn
    {

        /// <summary>
        /// The expression to show as a column.
        /// </summary>
        [JsonPropertyName("expression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Expression { get; set; }

    }

}
