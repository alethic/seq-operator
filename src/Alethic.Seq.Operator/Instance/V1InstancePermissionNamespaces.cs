using System.Text.Json.Serialization;

using k8s.Models;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The namespaces an <see cref="V1InstancePermission"/> applies to.
    /// </summary>
    public class V1InstancePermissionNamespaces
    {

        /// <summary>
        /// Specifies the set of namespaces this permission applies to.
        /// </summary>
        [JsonPropertyName("from")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1InstancePermissionNamespaceFrom? From { get; set; }

        /// <summary>
        /// Specifies how to select the namespaces. Selector must be specified when From is set to "Selector". In that
        /// case, only entities in Namespaces matching this Selector will be selected by this Instance. This field is
        /// ignored for other values of "From".
        /// </summary>
        [JsonPropertyName("selector")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1LabelSelector? Selector { get; set; }

    }

}
