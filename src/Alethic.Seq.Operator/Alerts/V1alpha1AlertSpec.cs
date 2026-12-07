using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// The spec of a <c>v1alpha1</c> Alert resource: the counterpart of <see cref="V1AlertSpec"/>.
    /// </summary>
    /// <remarks>
    /// Frozen as v1alpha1 was released: never change it. v1 has grown since; the conversion webhook converts between
    /// the two.
    /// </remarks>
    public class V1alpha1AlertSpec : V1InstanceEntitySpec<V1alpha1AlertConf>
    {

        /// <summary>
        /// The Instance resource for the Seq server the alert is in.
        /// </summary>
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <summary>
        /// The alert settings the operator writes to Seq.
        /// </summary>
        [JsonPropertyName("conf")]
        [Required]
        public V1alpha1AlertConf? Conf { get; set; }

    }

}
