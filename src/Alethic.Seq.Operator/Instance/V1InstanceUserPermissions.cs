using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Permissions on User resources in the namespaces an <see cref="V1InstancePermission"/> applies to. An User
    /// never adopts an user Seq already has, so there is no permission to attach.
    /// </summary>
    public class V1InstanceUserPermissions
    {

        /// <summary>
        /// Allowed to create new users. A user can be given any role, Administrator included, so grant this only to
        /// namespaces trusted to administer Seq.
        /// </summary>
        [JsonPropertyName("create")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Create { get; set; }

    }

}
