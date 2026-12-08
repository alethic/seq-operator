using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceRetentionPolicyPermissions"/>, frozen as released.
    /// Permissions on RetentionPolicy resources in the namespaces an <see cref="V1InstancePermission"/> applies to.
    /// </summary>
    public class V1alpha1InstanceRetentionPolicyPermissions
    {

        /// <summary>
        /// Allowed to create new retention policies.
        /// </summary>
        [JsonPropertyName("create")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Create { get; set; }

        /// <summary>
        /// Allowed to attach to existing retention policies.
        /// </summary>
        [JsonPropertyName("attach")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Attach { get; set; }

    }

}
