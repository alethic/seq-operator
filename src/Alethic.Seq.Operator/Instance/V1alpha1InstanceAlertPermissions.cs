using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceAlertPermissions"/>, frozen as released.
    /// Permissions on Alert resources in the namespaces an <see cref="V1InstancePermission"/> applies to.
    /// </summary>
    public class V1alpha1InstanceAlertPermissions
    {

        /// <summary>
        /// Allowed to create new alerts.
        /// </summary>
        [JsonPropertyName("create")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Create { get; set; }

        /// <summary>
        /// Allowed to attach to existing alerts.
        /// </summary>
        [JsonPropertyName("attach")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Attach { get; set; }

    }

}
