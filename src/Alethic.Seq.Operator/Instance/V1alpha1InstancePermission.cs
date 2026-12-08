using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Represents a set of entity permissions applied to a type of namespace.
    /// </summary>
    /// <remarks>
    /// Frozen as v1alpha1 was released: never change it. v1 has grown since; the conversion webhook converts between
    /// the two.
    /// </remarks>
    public class V1alpha1InstancePermission
    {

        /// <summary>
        /// Namespaces to be applied to.
        /// </summary>
        [JsonPropertyName("namespaces")]
        public V1alpha1InstancePermissionNamespaces? Namespaces { get; set; }

        /// <summary>
        /// Permissions to apply to alerts.
        /// </summary>
        [JsonPropertyName("alerts")]
        public V1alpha1InstanceAlertPermissions? Alerts { get; set; }

        /// <summary>
        /// Permissions to apply to API keys.
        /// </summary>
        [JsonPropertyName("apiKeys")]
        public V1alpha1InstanceApiKeyPermissions? ApiKeys { get; set; }

        /// <summary>
        /// Permissions to apply to retention policies.
        /// </summary>
        [JsonPropertyName("retentionPolicies")]
        public V1alpha1InstanceRetentionPolicyPermissions? RetentionPolicies { get; set; }

        /// <summary>
        /// Permissions to apply to signals.
        /// </summary>
        [JsonPropertyName("signals")]
        public V1alpha1InstanceSignalPermissions? Signals { get; set; }

    }

}
