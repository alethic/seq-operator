using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <remarks>
    /// Frozen as v1alpha1 was released: never change it. v1 has grown since, and the conversion webhook carries what
    /// v1alpha1 cannot hold; see <see cref="Conversion.V1alpha1Conversion"/>.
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
