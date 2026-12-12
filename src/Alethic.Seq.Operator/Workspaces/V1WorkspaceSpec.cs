using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Workspaces
{

    /// <summary>
    /// The spec of a Workspace resource.
    /// </summary>
    public class V1WorkspaceSpec : V1InstanceEntitySpec<V1WorkspaceConf>
    {

        /// <summary>
        /// The Instance resource for the Seq server the workspace is in.
        /// </summary>
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <summary>
        /// The workspace settings the operator writes to Seq.
        /// </summary>
        [JsonPropertyName("conf")]
        [Required]
        public V1WorkspaceConf? Conf { get; set; }

    }

}
