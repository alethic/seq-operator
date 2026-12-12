using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Permissions on SqlQuery resources in the namespaces an <see cref="V1InstancePermission"/> applies to. A SqlQuery
    /// never adopts a SQL query Seq already has, so there is no permission to attach.
    /// </summary>
    public class V1InstanceSqlQueryPermissions
    {

        /// <summary>
        /// Allowed to create new SQL queries.
        /// </summary>
        [JsonPropertyName("create")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Create { get; set; }

    }

}
