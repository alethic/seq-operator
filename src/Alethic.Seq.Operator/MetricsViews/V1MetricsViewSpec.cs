using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.MetricsViews
{

    /// <summary>
    /// The spec of a MetricsView resource.
    /// </summary>
    public class V1MetricsViewSpec : V1InstanceEntitySpec<V1MetricsViewConf>
    {

        /// <summary>
        /// The Instance resource for the Seq server the metrics view is in.
        /// </summary>
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <summary>
        /// The metrics view settings the operator writes to Seq.
        /// </summary>
        [JsonPropertyName("conf")]
        [Required]
        public V1MetricsViewConf? Conf { get; set; }

    }

}
