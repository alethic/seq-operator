using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.ExpressionIndexes
{

    /// <summary>
    /// The spec of a ExpressionIndex resource.
    /// </summary>
    public class V1ExpressionIndexSpec : V1InstanceEntitySpec<V1ExpressionIndexConf>
    {

        /// <summary>
        /// The Instance resource for the Seq server the expression index is in.
        /// </summary>
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <summary>
        /// The expression index settings the operator writes to Seq.
        /// </summary>
        [JsonPropertyName("conf")]
        [Required]
        public V1ExpressionIndexConf? Conf { get; set; }

    }

}
