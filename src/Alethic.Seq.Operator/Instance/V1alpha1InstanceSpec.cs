using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The spec of the deprecated <c>v1alpha1</c> version of an Instance.
    /// </summary>
    /// <remarks>
    /// Frozen as v1alpha1 was released: never change it. v1 has grown since; the conversion webhook converts between
    /// the two.
    /// </remarks>
    public class V1alpha1InstanceSpec : V1EntitySpec<InstanceConf>
    {

        /// <summary>
        /// Connection information for a remote instance.
        /// </summary>
        [JsonPropertyName("remote")]
        public InstanceRemoteSpec? Remote { get; set; }

        /// <summary>
        /// Connection information for the instance.
        /// </summary>
        [JsonPropertyName("deployment")]
        public InstanceDeploymentSpec? Deployment { get; set; }

        /// <summary>
        /// Permissions to apply on access to the instance. The first permission entry that matches the entity is applied.
        /// </summary>
        [JsonPropertyName("permissions")]
        public V1alpha1InstancePermission[]? Permissions { get; set; }

        /// <summary>
        /// Configuration to apply when reconcilling the entity.
        /// </summary>
        [JsonPropertyName("conf")]
        public InstanceConf? Conf { get; set; }

    }

}
