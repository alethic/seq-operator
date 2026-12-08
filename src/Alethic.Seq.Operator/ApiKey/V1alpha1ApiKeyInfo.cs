using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.ApiKey
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1ApiKeyInfo"/>, frozen as released.
    /// The API key as Seq holds it, mirrored in the status of an ApiKey resource. Seq never returns the token.
    /// </summary>
    public class V1alpha1ApiKeyInfo
    {

        /// <summary>
        /// The first few characters of the token, which Seq stores as plain text to help identify the key.
        /// </summary>
        [JsonPropertyName("tokenPrefix")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? TokenPrefix { get; set; }

        /// <summary>
        /// The friendly, human-readable title of the API key.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// Whether the key is the built-in, tokenless API key that represents unauthenticated HTTP ingestion.
        /// </summary>
        [JsonPropertyName("isDefault")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsDefault { get; set; }

        /// <summary>
        /// The ID of the user for whom this is a personal API key, or <c>null</c> if it is not one.
        /// </summary>
        [JsonPropertyName("ownerId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? OwnerId { get; set; }

        /// <summary>
        /// The Seq permissions assigned to the API key.
        /// </summary>
        [JsonPropertyName("permissions")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1alpha1ApiKeyPermission[]? Permissions { get; set; }

        /// <summary>
        /// The settings that control how events are ingested through the API key.
        /// </summary>
        [JsonPropertyName("inputSettings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1alpha1ApiKeyInputSettings? InputSettings { get; set; }

    }

}
