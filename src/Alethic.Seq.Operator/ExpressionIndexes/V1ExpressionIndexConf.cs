using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.ExpressionIndexes
{

    /// <summary>
    /// The expression index settings the operator writes to Seq. Seq cannot change an expression index, so changing
    /// either field replaces the index with a new one, which Seq then builds again.
    /// </summary>
    public class V1ExpressionIndexConf
    {

        /// <summary>
        /// The expression to index, such as <c>Application</c> or <c>ToLower(Tenant)</c>.
        /// </summary>
        [JsonPropertyName("expression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Expression { get; set; }

        /// <summary>
        /// A description of the index. Seq describes it by the user who created it if not set.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the configuration, or <c>null</c> if there is none. Checks
        /// only what can be checked without Kubernetes or Seq.
        /// </summary>
        /// <returns></returns>
        public string? Validate()
        {
            if (string.IsNullOrWhiteSpace(Expression))
                return "expression is required";

            return null;
        }

    }

}
