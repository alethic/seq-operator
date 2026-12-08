using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Permissions on Dashboard resources in the namespaces an <see cref="V1InstancePermission"/> applies to. A Dashboard
    /// never adopts a dashboard Seq already has, so there is no permission to attach.
    /// </summary>
    public class V1InstanceDashboardPermissions
    {

        /// <summary>
        /// Allowed to create new dashboards.
        /// </summary>
        [JsonPropertyName("create")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Create { get; set; }

    }

}
