using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Permissions on NuGetFeed resources in the namespaces an <see cref="V1InstancePermission"/> applies to. There is only
    /// <c>create</c>: a NuGetFeed never adopts a feed Seq already has.
    /// </summary>
    public class V1InstanceNuGetFeedPermissions
    {

        /// <summary>
        /// Allowed to create new NuGet feeds.
        /// </summary>
        [JsonPropertyName("create")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Create { get; set; }

    }

}
