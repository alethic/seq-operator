using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// One way of authenticating with a remote Seq instance. If both <see cref="Token"/> and <see cref="Login"/> are
    /// given, the token is tried first.
    /// </summary>
    public class InstanceRemoteAuthenticationSpec
    {

        /// <summary>
        /// If specified, indicates operations should use token authentication.
        /// </summary>
        [JsonPropertyName("token")]
        public InstanceTokenRemoteAuthenticationSpec? Token { get; set; }

        /// <summary>
        /// If specified, indicates login by username/password should be attempted.
        /// </summary>
        [JsonPropertyName("login")]
        public InstanceLoginRemoteAuthenticationSpec? Login { get; set; }

    }

}
