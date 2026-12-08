using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Permissions on App resources in the namespaces an <see cref="V1InstancePermission"/> applies to. There is only
    /// <c>create</c>: an App never adopts an app Seq already has.
    /// </summary>
    public class V1InstanceAppPermissions
    {

        /// <summary>
        /// Allowed to create new apps.
        /// </summary>
        [JsonPropertyName("create")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Create { get; set; }

    }

}
