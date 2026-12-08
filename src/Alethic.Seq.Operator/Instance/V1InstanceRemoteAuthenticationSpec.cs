using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// One way of authenticating with a remote Seq instance. If both <see cref="Token"/> and <see cref="Login"/> are
    /// given, the token is tried first.
    /// </summary>
    public class V1InstanceRemoteAuthenticationSpec
    {

        /// <summary>
        /// If specified, indicates operations should use token authentication.
        /// </summary>
        [JsonPropertyName("token")]
        public V1InstanceTokenRemoteAuthenticationSpec? Token { get; set; }

        /// <summary>
        /// If specified, indicates login by username/password should be attempted.
        /// </summary>
        [JsonPropertyName("login")]
        public V1InstanceLoginRemoteAuthenticationSpec? Login { get; set; }

    }

}
