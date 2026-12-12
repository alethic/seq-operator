using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.SqlQueries
{

    /// <summary>
    /// The SQL query as Seq holds it, mirrored in the status of a SqlQuery resource.
    /// </summary>
    public class V1SqlQueryInfo
    {

        /// <summary>
        /// The title of the query.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// The long-form description of the query.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// The query.
        /// </summary>
        [JsonPropertyName("sql")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Sql { get; set; }

        /// <summary>
        /// The ID of the user who owns the query; not set for a shared query.
        /// </summary>
        [JsonPropertyName("ownerId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? OwnerId { get; set; }

        /// <summary>
        /// If <c>true</c>, the query can only be modified by users with the Project permission.
        /// </summary>
        [JsonPropertyName("protected")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Protected { get; set; }

    }

}
