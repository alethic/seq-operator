using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.ApiKey
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1ApiKeyInit"/>, frozen as released.
    /// Values applied only when the operator creates the API key, and never reapplied, so they may be changed in Seq afterwards.
    /// Each field here is one that is meant to be adjusted live; fields the operator should own belong in <see cref="V1alpha1ApiKeyConf"/>.
    /// </summary>
    public class V1alpha1ApiKeyInit
    {

        /// <summary>
        /// Input settings applied only when the operator creates the API key.
        /// </summary>
        [JsonPropertyName("inputSettings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1alpha1ApiKeyInputSettingsInit? InputSettings { get; set; }

    }

}
