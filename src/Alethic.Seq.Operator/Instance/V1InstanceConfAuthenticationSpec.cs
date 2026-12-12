using System.Text.Json.Serialization;

using k8s.Models;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The authentication Seq uses. Set at most one of <see cref="Local"/>, <see cref="ActiveDirectory"/>,
    /// <see cref="Entra"/> and <see cref="Oidc"/>; an Instance that sets more is rejected. With none set, Seq's
    /// authentication provider is left as it is: authentication is never turned off by leaving the provider out.
    /// </summary>
    public class V1InstanceConfAuthenticationSpec
    {

        /// <summary>
        /// Authentication by the users and passwords Seq keeps itself.
        /// </summary>
        public class LocalAuth
        {

            /// <summary>
            /// The shortest password Seq accepts for its own users.
            /// </summary>
            [JsonPropertyName("minimumPasswordLength")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public long? MinimumPasswordLength { get; set; }

            /// <summary>
            /// The kinds of character a password of Seq's own users must include, as a string of any of <c>a</c> (a
            /// lowercase letter), <c>A</c> (an uppercase letter), <c>0</c> (a digit) and <c>!</c> (punctuation).
            /// </summary>
            [JsonPropertyName("passwordRequiredCharacterClasses")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? PasswordRequiredCharacterClasses { get; set; }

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
            /// How Seq proves who it is to Entra ID: <c>ClientSecret</c>, the client key, which is Seq's default;
            /// <c>SignedAssertionFile</c>, a signed token read from the file named by the
            /// <c>AZURE_FEDERATED_TOKEN_FILE</c> environment variable, such as the one
            /// <see cref="V1InstanceDeploymentSpec.WorkloadIdentity"/> gives a deployed Seq;
            /// <c>SignedAssertionFromManagedIdentity</c>, a token for the managed identity named by
            /// <see cref="ManagedIdentityClientId"/>; <c>CertificateFile</c>, a client certificate from the Seq server's
            /// certificates folder; or <c>CertificateThumbprint</c> or <c>CertificateSubject</c>, a client certificate
            /// from the Windows certificate store. Needs Seq 2026.2 or later.
            /// </summary>
            [JsonPropertyName("credentialType")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? CredentialType { get; set; }

            /// <summary>
            /// The client ID of the user-assigned managed identity the app registration trusts, for the
            /// <c>SignedAssertionFromManagedIdentity</c> credential type. Without it, the system-assigned identity is
            /// used.
            /// </summary>
            [JsonPropertyName("managedIdentityClientId")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? ManagedIdentityClientId { get; set; }

            /// <summary>
            /// The SHA-1 thumbprint of the client certificate, for the <c>CertificateThumbprint</c> credential type.
            /// </summary>
            [JsonPropertyName("clientCertificateThumbprint")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? ClientCertificateThumbprint { get; set; }

            /// <summary>
            /// The subject common name or distinguished name of the client certificate, for the
            /// <c>CertificateSubject</c> credential type.
            /// </summary>
            [JsonPropertyName("clientCertificateSubject")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? ClientCertificateSubject { get; set; }

            /// <summary>
            /// The client key in plain text. Deprecated: anyone who can read the Instance can read it. Use
            /// <see cref="ClientKeyRef"/>.
            /// </summary>
            [JsonPropertyName("clientKey")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? ClientKey { get; set; }

            /// <summary>
            /// A key of a Secret in the Instance's namespace holding the client key. Only the <c>ClientSecret</c>
            /// credential type uses one.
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

            /// <summary>
            /// Where the provider sends people after they sign out of Seq. Needs Seq 2026.2 or later.
            /// </summary>
            [JsonPropertyName("endSessionRedirectUri")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? EndSessionRedirectUri { get; set; }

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

        /// <summary>
        /// Whether Seq serves the SCIM 2.0 user provisioning endpoints under <c>/scim/v2</c>, which work only while
        /// authentication is on. Needs Seq 2026.2 or later.
        /// </summary>
        [JsonPropertyName("scimEnabled")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? ScimEnabled { get; set; }

    }

}
