using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.SqlQueries
{

    /// <summary>
    /// The spec of a SqlQuery resource.
    /// </summary>
    public class V1SqlQuerySpec : V1InstanceEntitySpec<V1SqlQueryConf>
    {

        /// <summary>
        /// The Instance resource for the Seq server the SQL query is in.
        /// </summary>
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <summary>
        /// The SQL query settings the operator writes to Seq.
        /// </summary>
        [JsonPropertyName("conf")]
        [Required]
        public V1SqlQueryConf? Conf { get; set; }

    }

}
