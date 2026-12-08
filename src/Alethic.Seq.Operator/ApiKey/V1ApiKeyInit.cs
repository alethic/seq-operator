using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.ApiKey
{

    /// <summary>
    /// Values applied only when the operator creates the API key, and never reapplied, so they may be changed in Seq afterwards.
    /// Each field here is one that is meant to be adjusted live; fields the operator should own belong in <see cref="V1ApiKeyConf"/>.
    /// </summary>
    public class V1ApiKeyInit
    {

        /// <summary>
        /// Input settings applied only when the operator creates the API key.
        /// </summary>
        [JsonPropertyName("inputSettings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1ApiKeyInputSettingsInit? InputSettings { get; set; }

        /// <summary>
        /// Returns an error if <paramref name="conf"/> also sets a field set here: conf is applied on every reconcile, so the
        /// value here would never take effect.
        /// </summary>
        /// <param name="conf"></param>
        /// <returns></returns>
        public string? Validate(V1ApiKeyConf? conf)
        {
            if (InputSettings?.MinimumLevel is not null && conf?.InputSettings?.MinimumLevel is not null)
                return "inputSettings.minimumLevel cannot be set in both init and conf";

            return null;
        }

    }

}
