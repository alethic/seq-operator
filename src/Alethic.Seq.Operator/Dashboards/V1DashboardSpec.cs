using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// The spec of a Dashboard resource.
    /// </summary>
    public class V1DashboardSpec : V1InstanceEntitySpec<V1DashboardConf>
    {

        /// <summary>
        /// The Instance resource for the Seq server the dashboard is in.
        /// </summary>
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <summary>
        /// The dashboard settings the operator writes to Seq.
        /// </summary>
        [JsonPropertyName("conf")]
        [Required]
        public V1DashboardConf? Conf { get; set; }

    }

}
