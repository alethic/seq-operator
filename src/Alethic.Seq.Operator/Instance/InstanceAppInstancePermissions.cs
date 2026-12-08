using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Permissions on AppInstance resources in the namespaces an <see cref="InstancePermission"/> applies to. There is only
    /// <c>create</c>: an AppInstance never adopts an app instance Seq already has.
    /// </summary>
    public class InstanceAppInstancePermissions
    {

        /// <summary>
        /// Allowed to create new app instances.
        /// </summary>
        [JsonPropertyName("create")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Create { get; set; }

    }

}
