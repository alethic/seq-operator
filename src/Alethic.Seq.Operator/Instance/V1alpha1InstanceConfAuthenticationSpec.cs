using System.Text.Json.Serialization;

using k8s.Models;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceConfAuthenticationSpec"/>, frozen as released.
    /// The authentication Seq uses. Set one of <see cref="Local"/>, <see cref="ActiveDirectory"/>, <see cref="Entra"/>
    /// and <see cref="Oidc"/>; if more are set, the first in that order is used. With none set, authentication is
    /// turned off.
    /// </summary>
    public class V1alpha1InstanceConfAuthenticationSpec
    {

        /// <summary>
        /// Authentication by the users and passwords Seq keeps itself.
        /// </summary>
        public class LocalAuth
        {



        }

        /// <summary>
        /// Authentication through Active Directory.
        /// </summary>
        public class ActiveDirectoryAuth
        {

            /// <summary>
            /// The Active Directory group whose members Seq gives access automatically.
            /// </summary>
            [JsonPropertyName("automaticAccessADGroup")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? AutomaticAccessADGroup { get; set; }

        }

        /// <summary>
        /// Authentication through Microsoft Entra ID.
        /// </summary>
        public class EntraAuth
        {

            /// <summary>
            /// The Entra ID authority.
            /// </summary>
            [JsonPropertyName("authority")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? Authority { get; set; }

            /// <summary>
            /// The client ID Seq is registered with in Entra ID.
            /// </summary>
            [JsonPropertyName("clientId")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? ClientId { get; set; }

            /// <summary>
            /// The client key in plain text. Deprecated: anyone who can read the Instance can read it. Use
            /// <see cref="ClientKeyRef"/>.
            /// </summary>
            [JsonPropertyName("clientKey")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? ClientKey { get; set; }

            /// <summary>
            /// A key of a Secret in the Instance's namespace holding the client key.
            /// </summary>
            [JsonPropertyName("clientKeyRef")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public V1SecretKeySelector? ClientKeyRef { get; set; }

            /// <summary>
            /// The Entra ID tenant ID.
            /// </summary>
            [JsonPropertyName("tenantId")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? TenantId { get; set; }

        }

        /// <summary>
        /// Authentication through an OpenID Connect provider.
        /// </summary>
        public class OidcAuth
        {

            /// <summary>
            /// The OpenID Connect authority.
            /// </summary>
            [JsonPropertyName("authority")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? Authority { get; set; }

            /// <summary>
            /// The client ID Seq is registered with at the provider.
            /// </summary>
            [JsonPropertyName("clientId")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? ClientId { get; set; }

            /// <summary>
            /// The client secret in plain text. Deprecated: anyone who can read the Instance can read it. Use
            /// <see cref="ClientSecretRef"/>.
            /// </summary>
            [JsonPropertyName("clientSecret")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? ClientSecret { get; set; }

            /// <summary>
            /// A key of a Secret in the Instance's namespace holding the client secret.
            /// </summary>
            [JsonPropertyName("clientSecretRef")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public V1SecretKeySelector? ClientSecretRef { get; set; }

            /// <summary>
            /// The scopes Seq requests from the provider.
            /// </summary>
            [JsonPropertyName("scopes")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string[]? Scopes { get; set; }

            /// <summary>
            /// The address of the provider's OpenID Connect metadata.
            /// </summary>
            [JsonPropertyName("metadataAddress")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? MetadataAddress { get; set; }

        }

        /// <summary>
        /// Use the users and passwords Seq keeps itself.
        /// </summary>
        [JsonPropertyName("local")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public LocalAuth? Local { get; set; }

        /// <summary>
        /// Use Active Directory.
        /// </summary>
        [JsonPropertyName("activeDirectory")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ActiveDirectoryAuth? ActiveDirectory { get; set; }

        /// <summary>
        /// Use Microsoft Entra ID.
        /// </summary>
        [JsonPropertyName("entra")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public EntraAuth? Entra { get; set; }

        /// <summary>
        /// Use an OpenID Connect provider.
        /// </summary>
        [JsonPropertyName("oidc")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public OidcAuth? Oidc { get; set; }

        /// <summary>
        /// Whether Seq creates a user for anyone the provider authenticates. Applies to Active Directory, Entra ID and
        /// OpenID Connect.
        /// </summary>
        [JsonPropertyName("automaticallyProvisionAuthenticatedUsers")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? AutomaticallyProvisionAuthenticatedUsers { get; set; }

    }

}
