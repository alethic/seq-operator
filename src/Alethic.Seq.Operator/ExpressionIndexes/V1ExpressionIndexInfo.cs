using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.ExpressionIndexes
{

    /// <summary>
    /// The expression index as Seq holds it, mirrored in the status of an ExpressionIndex resource.
    /// </summary>
    public class V1ExpressionIndexInfo
    {

        /// <summary>
        /// The indexed expression.
        /// </summary>
        [JsonPropertyName("expression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Expression { get; set; }

        /// <summary>
        /// The description of the index.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

    }

}
