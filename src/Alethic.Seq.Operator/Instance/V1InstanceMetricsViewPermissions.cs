using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Permissions on MetricsView resources in the namespaces an <see cref="V1InstancePermission"/> applies to. A
    /// MetricsView never adopts a metrics view Seq already has, so there is no permission to attach.
    /// </summary>
    public class V1InstanceMetricsViewPermissions
    {

        /// <summary>
        /// Allowed to create new metrics views.
        /// </summary>
        [JsonPropertyName("create")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Create { get; set; }

    }

}
