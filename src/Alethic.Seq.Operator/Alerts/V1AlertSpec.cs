using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// The spec of an Alert resource.
    /// </summary>
    public class V1AlertSpec : V1InstanceEntitySpec<V1AlertConf>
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
        public V1AlertConf? Conf { get; set; }

    }

}
