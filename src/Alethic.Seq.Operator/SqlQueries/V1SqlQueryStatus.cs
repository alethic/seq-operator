using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.SqlQueries
{

    /// <summary>
    /// The status of a SqlQuery resource.
    /// </summary>
    public class V1SqlQueryStatus : V1InstanceEntityStatus<V1SqlQueryInfo>
    {

        /// <summary>
        /// The ID of the SQL query in Seq, set once the operator has created it.
        /// </summary>
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("server")]
        public string? Server { get; set; }

        /// <summary>
        /// The SQL query as Seq last reported it.
        /// </summary>
        [JsonPropertyName("info")]
        public V1SqlQueryInfo? Info { get; set; }

        /// <summary>
        /// The conditions of the resource: <c>Ready</c> and <c>Healthy</c>.
        /// </summary>
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
