using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceRemoteAuthenticationSpec"/>, frozen as released.
    /// One way of authenticating with a remote Seq instance. If both <see cref="Token"/> and <see cref="Login"/> are
    /// given, the token is tried first.
    /// </summary>
    public class V1alpha1InstanceRemoteAuthenticationSpec
    {

        /// <summary>
        /// If specified, indicates operations should use token authentication.
        /// </summary>
        [JsonPropertyName("token")]
        public V1alpha1InstanceTokenRemoteAuthenticationSpec? Token { get; set; }

        /// <summary>
        /// If specified, indicates login by username/password should be attempted.
        /// </summary>
        [JsonPropertyName("login")]
        public V1alpha1InstanceLoginRemoteAuthenticationSpec? Login { get; set; }

    }

}
