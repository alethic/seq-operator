using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

using k8s.Models;

namespace Alethic.Seq.Operator.Users
{

    /// <summary>
    /// The user settings the operator writes to Seq. A field left out is not changed in Seq.
    /// </summary>
    public class V1UserConf
    {

        /// <summary>
        /// The name the user signs in with. Required to create the user.
        /// </summary>
        [JsonPropertyName("username")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Username { get; set; }

        /// <summary>
        /// A name shown for the user in place of the username.
        /// </summary>
        [JsonPropertyName("displayName")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? DisplayName { get; set; }

        /// <summary>
        /// The email address of the user, which Seq also uses to show a Gravatar for them.
        /// </summary>
        [JsonPropertyName("emailAddress")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? EmailAddress { get; set; }

        /// <summary>
        /// The roles that grant the user their permissions, each by its title, such as <c>Administrator</c> or
        /// <c>User (read/write)</c>, or by its ID, such as <c>role-ro</c>. Replaces the roles Seq has.
        /// </summary>
        [JsonPropertyName("roles")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? Roles { get; set; }

        /// <summary>
        /// A key of a Secret in the namespace of the user holding the password the user signs in with, when Seq uses its
        /// own, local, authentication. Seq never returns the password, so it is sent only when the Secret changes.
        /// </summary>
        [JsonPropertyName("passwordRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SecretKeySelector? PasswordRef { get; set; }

        /// <summary>
        /// If <c>true</c>, the user must change their password the next time they sign in. Seq sets this for a new
        /// user unless told otherwise. It is applied when the user is created and whenever the password is sent, not on
        /// every reconcile: Seq clears it once the user has changed their password.
        /// </summary>
        [JsonPropertyName("mustChangePassword")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? MustChangePassword { get; set; }

        /// <summary>
        /// A filter applied to every search and query the user runs. A filter with an empty <c>filter</c> removes it.
        /// </summary>
        [JsonPropertyName("viewFilter")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DescriptiveFilter? ViewFilter { get; set; }

        /// <summary>
        /// If <c>true</c>, the user cannot sign in, their sessions are ended and the API keys they own stop working. The
        /// account and everything it owns are kept, and setting this back to <c>false</c> reactivates it.
        /// </summary>
        [JsonPropertyName("deactivated")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Deactivated { get; set; }

        /// <summary>
        /// The authentication provider the user signs in through, such as <c>Microsoft Entra ID</c>, when that is not
        /// the one Seq is set up with.
        /// </summary>
        [JsonPropertyName("authenticationProvider")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AuthenticationProvider { get; set; }

        /// <summary>
        /// The identifier that links the user to their identity with the authentication provider, so that a user made
        /// here is the one who signs in through it.
        /// </summary>
        [JsonPropertyName("authenticationProviderUniqueIdentifier")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AuthenticationProviderUniqueIdentifier { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the configuration, or <c>null</c> if there is none. Checks
        /// only what can be checked without Kubernetes or Seq.
        /// </summary>
        /// <returns></returns>
        public string? Validate()
        {
            if (Username is not null && string.IsNullOrWhiteSpace(Username))
                return "username cannot be empty";

            if (Roles is not null)
                for (var i = 0; i < Roles.Count; i++)
                    if (string.IsNullOrWhiteSpace(Roles[i]))
                        return $"roles[{i}] is empty";

            if (PasswordRef is not null && (string.IsNullOrWhiteSpace(PasswordRef.Name) || string.IsNullOrWhiteSpace(PasswordRef.Key)))
                return "passwordRef must set name and key";

            return null;
        }

    }

}
