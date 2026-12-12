using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Gives a deployed Seq a token for workload identity federation: its ServiceAccount's token, projected into the
    /// pod for an audience, with <c>AZURE_FEDERATED_TOKEN_FILE</c> naming the file. An identity provider that trusts the
    /// cluster's service account issuer, such as an Entra ID app registration with a federated identity credential for
    /// the ServiceAccount, accepts the token in place of a client secret.
    /// </summary>
    public class V1InstanceDeploymentWorkloadIdentitySpec
    {

        /// <summary>
        /// The audience the token is issued for. Defaults to <see cref="DefaultAudience"/>, the audience Entra ID
        /// expects.
        /// </summary>
        [JsonPropertyName("audience")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Audience { get; set; }

        /// <summary>
        /// How long, in seconds, each token is issued for. Defaults to <see cref="DefaultExpirationSeconds"/>; Kubernetes
        /// refuses less than 600. The kubelet replaces the token before it expires.
        /// </summary>
        [JsonPropertyName("expirationSeconds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? ExpirationSeconds { get; set; }

        /// <summary>
        /// The audience Entra ID expects of a federated token.
        /// </summary>
        public const string DefaultAudience = "api://AzureADTokenExchange";

        /// <summary>
        /// How long a token is issued for when <see cref="ExpirationSeconds"/> is not given: an hour.
        /// </summary>
        public const long DefaultExpirationSeconds = 3600;

    }

}
