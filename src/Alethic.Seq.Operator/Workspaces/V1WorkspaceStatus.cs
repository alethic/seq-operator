using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Workspaces
{

    /// <summary>
    /// The status of a Workspace resource.
    /// </summary>
    public class V1WorkspaceStatus : V1InstanceEntityStatus<V1WorkspaceInfo>
    {

        /// <summary>
        /// The ID of the workspace in Seq, set once the operator has created it.
        /// </summary>
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("server")]
        public string? Server { get; set; }

        /// <summary>
        /// The workspace as Seq last reported it.
        /// </summary>
        [JsonPropertyName("info")]
        public V1WorkspaceInfo? Info { get; set; }

        /// <summary>
        /// The conditions of the resource: <c>Ready</c> and <c>Healthy</c>.
        /// </summary>
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
