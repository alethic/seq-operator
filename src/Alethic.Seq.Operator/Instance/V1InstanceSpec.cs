using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The desired state of an Instance.
    /// </summary>
    public partial class V1InstanceSpec : V1EntitySpec<V1InstanceConf>
    {

        /// <summary>
        /// Connection information for a remote instance.
        /// </summary>
        [JsonPropertyName("remote")]
        public V1InstanceRemoteSpec? Remote { get; set; }

        /// <summary>
        /// Connection information for the instance.
        /// </summary>
        [JsonPropertyName("deployment")]
        public V1InstanceDeploymentSpec? Deployment { get; set; }

        /// <summary>
        /// Permissions to apply on access to the instance. The first permission entry that matches the entity is applied.
        /// </summary>
        [JsonPropertyName("permissions")]
        public V1InstancePermission[]? Permissions { get; set; }

        /// <summary>
        /// Configuration to apply when reconcilling the entity.
        /// </summary>
        [JsonPropertyName("conf")]
        public V1InstanceConf? Conf { get; set; }

    }

}
