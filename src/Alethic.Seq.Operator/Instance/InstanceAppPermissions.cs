using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Permissions on App resources in the namespaces an <see cref="InstancePermission"/> applies to. There is only
    /// <c>create</c>: an App never adopts an app Seq already has.
    /// </summary>
    public class InstanceAppPermissions
    {

        /// <summary>
        /// Allowed to create new apps.
        /// </summary>
        [JsonPropertyName("create")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Create { get; set; }

    }

}
