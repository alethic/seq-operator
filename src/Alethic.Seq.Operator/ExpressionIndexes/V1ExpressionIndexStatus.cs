using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.ExpressionIndexes
{

    /// <summary>
    /// The status of a ExpressionIndex resource.
    /// </summary>
    public class V1ExpressionIndexStatus : V1InstanceEntityStatus<V1ExpressionIndexInfo>
    {

        /// <summary>
        /// The ID of the expression index in Seq, set once the operator has created it.
        /// </summary>
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("server")]
        public string? Server { get; set; }

        /// <summary>
        /// The expression of an index the operator has asked Seq to create, set until the ID of the index is recorded. If
        /// the operator stops in between, it takes back the index it made on that expression rather than ask for it
        /// again, which Seq would refuse.
        /// </summary>
        [JsonPropertyName("pendingExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PendingExpression { get; set; }

        /// <summary>
        /// The expression index as Seq last reported it.
        /// </summary>
        [JsonPropertyName("info")]
        public V1ExpressionIndexInfo? Info { get; set; }

        /// <summary>
        /// The conditions of the resource: <c>Ready</c> and <c>Healthy</c>.
        /// </summary>
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
