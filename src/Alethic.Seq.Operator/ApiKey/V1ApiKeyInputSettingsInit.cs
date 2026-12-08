using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.ApiKey
{

    /// <summary>
    /// Input settings applied only when the operator creates the API key.
    /// </summary>
    public class V1ApiKeyInputSettingsInit
    {

        /// <summary>
        /// The starting minimum level at which events received using the key will be ingested. Clients that honour Seq's level
        /// control follow it, so it may be lowered in Seq while investigating a problem, and raised again, without a deployment.
        /// </summary>
        [JsonPropertyName("minimumLevel")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1LogEventLevel? MinimumLevel { get; set; }

    }

}
