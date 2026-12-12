using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Workspaces
{

    /// <summary>
    /// What a workspace includes, by the IDs of the objects in Seq.
    /// </summary>
    public class V1WorkspaceContentInfo
    {

        /// <summary>
        /// The IDs of the signals in the workspace.
        /// </summary>
        [JsonPropertyName("signalIds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? SignalIds { get; set; }

        /// <summary>
        /// The IDs of the SQL queries in the workspace.
        /// </summary>
        [JsonPropertyName("sqlQueryIds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? SqlQueryIds { get; set; }

        /// <summary>
        /// The IDs of the dashboards in the workspace.
        /// </summary>
        [JsonPropertyName("dashboardIds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? DashboardIds { get; set; }

        /// <summary>
        /// The IDs of the metrics views in the workspace.
        /// </summary>
        [JsonPropertyName("metricsViewIds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? MetricsViewIds { get; set; }

    }

}
