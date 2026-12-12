using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Represents a set of entity permissions applied to a type of namespace.
    /// </summary>
    public class V1InstancePermission
    {

        /// <summary>
        /// Namespaces to be applied to.
        /// </summary>
        [JsonPropertyName("namespaces")]
        public V1InstancePermissionNamespaces? Namespaces { get; set; }

        /// <summary>
        /// Permissions to apply to alerts.
        /// </summary>
        [JsonPropertyName("alerts")]
        public V1InstanceAlertPermissions? Alerts { get; set; }

        /// <summary>
        /// Permissions to apply to app instances.
        /// </summary>
        [JsonPropertyName("appInstances")]
        public V1InstanceAppInstancePermissions? AppInstances { get; set; }

        /// <summary>
        /// Permissions to apply to apps.
        /// </summary>
        [JsonPropertyName("apps")]
        public V1InstanceAppPermissions? Apps { get; set; }

        /// <summary>
        /// Permissions to apply to API keys.
        /// </summary>
        [JsonPropertyName("apiKeys")]
        public V1InstanceApiKeyPermissions? ApiKeys { get; set; }

        /// <summary>
        /// Permissions to apply to dashboards.
        /// </summary>
        [JsonPropertyName("dashboards")]
        public V1InstanceDashboardPermissions? Dashboards { get; set; }

        /// <summary>
        /// Permissions to apply to expression indexes.
        /// </summary>
        [JsonPropertyName("expressionIndexes")]
        public V1InstanceExpressionIndexPermissions? ExpressionIndexes { get; set; }

        /// <summary>
        /// Permissions to apply to metrics views.
        /// </summary>
        [JsonPropertyName("metricsViews")]
        public V1InstanceMetricsViewPermissions? MetricsViews { get; set; }

        /// <summary>
        /// Permissions to apply to NuGet feeds.
        /// </summary>
        [JsonPropertyName("nuGetFeeds")]
        public V1InstanceNuGetFeedPermissions? NuGetFeeds { get; set; }

        /// <summary>
        /// Permissions to apply to retention policies.
        /// </summary>
        [JsonPropertyName("retentionPolicies")]
        public V1InstanceRetentionPolicyPermissions? RetentionPolicies { get; set; }

        /// <summary>
        /// Permissions to apply to signals.
        /// </summary>
        [JsonPropertyName("signals")]
        public V1InstanceSignalPermissions? Signals { get; set; }

        /// <summary>
        /// Permissions to apply to SQL queries.
        /// </summary>
        [JsonPropertyName("sqlQueries")]
        public V1InstanceSqlQueryPermissions? SqlQueries { get; set; }

        /// <summary>
        /// Permissions to apply to users.
        /// </summary>
        [JsonPropertyName("users")]
        public V1InstanceUserPermissions? Users { get; set; }

        /// <summary>
        /// Permissions to apply to workspaces.
        /// </summary>
        [JsonPropertyName("workspaces")]
        public V1InstanceWorkspacePermissions? Workspaces { get; set; }

    }

}
