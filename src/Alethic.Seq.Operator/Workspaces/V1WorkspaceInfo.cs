using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Workspaces
{

    /// <summary>
    /// The workspace as Seq holds it, mirrored in the status of a Workspace resource.
    /// </summary>
    public class V1WorkspaceInfo
    {

        /// <summary>
        /// The title of the workspace.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// The long-form description of the workspace.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// The ID of the user who owns the workspace; not set for a shared workspace.
        /// </summary>
        [JsonPropertyName("ownerId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? OwnerId { get; set; }

        /// <summary>
        /// If <c>true</c>, the workspace can only be modified by users with the Project permission.
        /// </summary>
        [JsonPropertyName("protected")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Protected { get; set; }

        /// <summary>
        /// The signals selected when the workspace is opened, in Seq's notation: <c>,</c> is an intersection and
        /// <c>~</c> a union.
        /// </summary>
        [JsonPropertyName("defaultSignalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? DefaultSignalExpression { get; set; }

        /// <summary>
        /// What the workspace includes.
        /// </summary>
        [JsonPropertyName("content")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1WorkspaceContentInfo? Content { get; set; }

    }

}
