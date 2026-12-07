using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Alerts
{

    /// <remarks>
    /// Frozen as v1alpha1 was released: never change it. v1 has grown since, and the conversion webhook carries what
    /// v1alpha1 cannot hold; see <see cref="Conversion.V1alpha1Conversion"/>.
    /// </remarks>
    public class V1alpha1AlertSpec : V1InstanceEntitySpec<V1alpha1AlertConf>
    {

        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        [JsonPropertyName("conf")]
        [Required]
        public V1alpha1AlertConf? Conf { get; set; }

    }

}
