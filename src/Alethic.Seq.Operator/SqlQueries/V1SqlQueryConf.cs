using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.SqlQueries
{

    /// <summary>
    /// The SQL query settings the operator writes to Seq. A field left out is not changed in Seq.
    /// </summary>
    public class V1SqlQueryConf
    {

        /// <summary>
        /// A friendly, human-readable title for the query.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// A long-form description of the query. An empty string clears it.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// The query, such as <c>select count(*) from stream group by @Level</c>.
        /// </summary>
        [JsonPropertyName("sql")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Sql { get; set; }

        /// <summary>
        /// If <c>true</c>, the query can only be modified by users with the Project permission.
        /// </summary>
        [JsonPropertyName("protected")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Protected { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the configuration, or <c>null</c> if there is none. Checks
        /// only what can be checked without Kubernetes or Seq.
        /// </summary>
        /// <returns></returns>
        public string? Validate()
        {
            if (Title is not null && string.IsNullOrWhiteSpace(Title))
                return "title cannot be empty";

            if (Sql is not null && string.IsNullOrWhiteSpace(Sql))
                return "sql cannot be empty";

            return null;
        }

    }

}
