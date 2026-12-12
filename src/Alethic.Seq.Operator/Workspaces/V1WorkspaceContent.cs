using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Workspaces
{

    /// <summary>
    /// What a workspace includes. Each item is a resource of the operator, by name, or an object in Seq, by its ID. A
    /// list that is set replaces the list in Seq; an empty list clears it, and one left out is not changed.
    /// </summary>
    public class V1WorkspaceContent
    {

        /// <summary>
        /// The signals in the workspace: Signal resources, or signals in Seq by ID, such as <c>signal-m33301</c>.
        /// </summary>
        [JsonPropertyName("signalRefs")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1EntityReference>? SignalRefs { get; set; }

        /// <summary>
        /// The SQL queries in the workspace: SqlQuery resources, or queries in Seq by ID.
        /// </summary>
        [JsonPropertyName("sqlQueryRefs")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1EntityReference>? SqlQueryRefs { get; set; }

        /// <summary>
        /// The dashboards in the workspace: Dashboard resources, or dashboards in Seq by ID.
        /// </summary>
        [JsonPropertyName("dashboardRefs")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1EntityReference>? DashboardRefs { get; set; }

        /// <summary>
        /// The metrics views in the workspace: MetricsView resources, or views in Seq by ID.
        /// </summary>
        [JsonPropertyName("metricsViewRefs")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1EntityReference>? MetricsViewRefs { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the content, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="path">Where the content is in the spec, for the message.</param>
        /// <returns></returns>
        public string? Validate(string path)
        {
            foreach (var (references, name) in new[] { (SignalRefs, "signalRefs"), (SqlQueryRefs, "sqlQueryRefs"), (DashboardRefs, "dashboardRefs"), (MetricsViewRefs, "metricsViewRefs") })
            {
                if (references is null)
                    continue;

                for (var i = 0; i < references.Count; i++)
                {
                    if (references[i] is not { } reference)
                        return $"{path}.{name}[{i}] is empty";

                    if (reference.Validate($"{path}.{name}[{i}]") is string msg)
                        return msg;
                }
            }

            return null;
        }

    }

}
