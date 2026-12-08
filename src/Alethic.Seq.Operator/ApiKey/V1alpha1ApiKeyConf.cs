using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.ApiKey
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1ApiKeyConf"/>, frozen as released.
    /// The API key settings the operator writes to Seq. A field left out is not changed in Seq, except the title, which
    /// then defaults to one the operator generates.
    /// </summary>
    public class V1alpha1ApiKeyConf
    {

        /// <summary>
        /// A friendly, human-readable title for the API key. If left out, the key is titled <c>SeqOperatorApiKey_</c>
        /// followed by the UID of the resource. Setting it needs the referenced Seq instance to permit setting titles.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// The Seq permissions assigned to the API key. A list that is set replaces the permissions in Seq. Each must be
        /// one the referenced Seq instance permits API keys in this namespace to assign.
        /// </summary>
        [JsonPropertyName("permissions")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1alpha1ApiKeyPermission[]? Permissions { get; set; }

        /// <summary>
        /// Settings that control how events are ingested through the API key.
        /// </summary>
        [JsonPropertyName("inputSettings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1alpha1ApiKeyInputSettings? InputSettings { get; set; }

    }

}
