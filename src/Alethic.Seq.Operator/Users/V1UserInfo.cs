using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.Users
{

    /// <summary>
    /// The user as Seq holds it, mirrored in the status of a User resource.
    /// </summary>
    public class V1UserInfo
    {

        /// <summary>
        /// The name the user signs in with.
        /// </summary>
        [JsonPropertyName("username")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Username { get; set; }

        /// <summary>
        /// The name shown for the user.
        /// </summary>
        [JsonPropertyName("displayName")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? DisplayName { get; set; }

        /// <summary>
        /// The email address of the user.
        /// </summary>
        [JsonPropertyName("emailAddress")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? EmailAddress { get; set; }

        /// <summary>
        /// The IDs of the roles of the user.
        /// </summary>
        [JsonPropertyName("roleIds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? RoleIds { get; set; }

        /// <summary>
        /// If <c>true</c>, the user must change their password the next time they sign in.
        /// </summary>
        [JsonPropertyName("mustChangePassword")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? MustChangePassword { get; set; }

        /// <summary>
        /// The filter applied to every search and query the user runs.
        /// </summary>
        [JsonPropertyName("viewFilter")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DescriptiveFilter? ViewFilter { get; set; }

        /// <summary>
        /// If <c>true</c>, the user is deactivated and cannot sign in.
        /// </summary>
        [JsonPropertyName("deactivated")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Deactivated { get; set; }

        /// <summary>
        /// The authentication provider the user signs in through.
        /// </summary>
        [JsonPropertyName("authenticationProvider")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AuthenticationProvider { get; set; }

        /// <summary>
        /// The identifier that links the user to their identity with the authentication provider.
        /// </summary>
        [JsonPropertyName("authenticationProviderUniqueIdentifier")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AuthenticationProviderUniqueIdentifier { get; set; }

        /// <summary>
        /// The identifier an external provisioning system gave the user through SCIM, if it manages them.
        /// </summary>
        [JsonPropertyName("scimExternalId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ScimExternalId { get; set; }

    }

}
