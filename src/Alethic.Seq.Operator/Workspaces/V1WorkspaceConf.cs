using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.Workspaces
{

    /// <summary>
    /// The workspace settings the operator writes to Seq. A field left out is not changed in Seq.
    /// </summary>
    public class V1WorkspaceConf
    {

        /// <summary>
        /// A friendly, human-readable title for the workspace.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// A long-form description of the workspace. An empty string clears it.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// If <c>true</c>, the workspace can only be modified by users with the Project permission.
        /// </summary>
        [JsonPropertyName("protected")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Protected { get; set; }

        /// <summary>
        /// The signals selected when the workspace is opened. <c>{}</c> means no signals.
        /// </summary>
        [JsonPropertyName("defaultSignalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SignalExpression? DefaultSignalExpression { get; set; }

        /// <summary>
        /// The signals, SQL queries, dashboards and metrics views the workspace includes.
        /// </summary>
        [JsonPropertyName("content")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1WorkspaceContent? Content { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the configuration, or <c>null</c> if there is none. Checks
        /// only what can be checked without Kubernetes or Seq.
        /// </summary>
        /// <returns></returns>
        public string? Validate()
        {
            if (Title is not null && string.IsNullOrWhiteSpace(Title))
                return "title cannot be empty";

            if (DefaultSignalExpression?.Validate("defaultSignalExpression") is string signalMessage)
                return signalMessage;

            if (Content?.Validate("content") is string contentMessage)
                return contentMessage;

            return null;
        }

        /// <summary>
        /// Returns every Signal resource the configuration references by name, in its default signal expression and its
        /// content.
        /// </summary>
        /// <returns></returns>
        public IEnumerable<V1EntityReference> SignalReferences()
        {
            var expression = DefaultSignalExpression?.References() ?? [];
            var content = (Content?.SignalRefs ?? []).Where(i => i is { Id: null });
            return expression.Concat(content);
        }

    }

}
