using System.Text.Json.Serialization;

using k8s.Models;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceLoginRemoteAuthenticationSpec"/>, frozen as released.
    /// Describes information to authenticate with Seq using a username and password.
    /// </summary>
    public class V1alpha1InstanceLoginRemoteAuthenticationSpec
    {

        /// <summary>
        /// Secret in the Instance's namespace holding the login in its <c>username</c> and <c>password</c> keys. An
        /// optional <c>firstRun</c> key holds a password to try when <c>password</c> is rejected.
        /// </summary>
        [JsonPropertyName("secretRef")]
        [Required]
        public V1SecretReference? SecretRef { get; set; }

    }

}
