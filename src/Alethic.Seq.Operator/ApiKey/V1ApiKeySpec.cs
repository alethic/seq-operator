using System.Text.Json.Serialization;

using k8s.Models;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.ApiKey
{

    /// <summary>
    /// The spec of a <see cref="V1ApiKey"/>: the Seq instance the key is in, the secret its token is read from or
    /// written to, the settings to write to it, and the values set only when it is created.
    /// </summary>
    public class V1ApiKeySpec : V1InstanceEntitySpec<V1ApiKeyConf>
    {

        /// <inheritdoc />
        [JsonPropertyName("instanceRef")]
        [Required]
        public V1InstanceReference? InstanceRef { get; set; }

        /// <summary>
        /// Reference to secret where the ApiKey will be read from or stored to.
        /// </summary>
        [JsonPropertyName("secretRef")]
        public V1SecretReference? SecretRef { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("conf")]
        [Required]
        public V1ApiKeyConf? Conf { get; set; }

        /// <summary>
        /// Values applied only when the operator creates the key, and never reapplied, so they may be changed in Seq afterwards.
        /// </summary>
        [JsonPropertyName("init")]
        public V1ApiKeyInit? Init { get; set; }

    }

}
