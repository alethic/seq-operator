using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// A notification channel of an alert, as Seq reports it.
    /// </summary>
    public class AlertNotificationChannelInfo
    {

        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; set; }

        [JsonPropertyName("appInstanceId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AppInstanceId { get; set; }

        [JsonPropertyName("message")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Message { get; set; }

        [JsonPropertyName("includeContributingEvents")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IncludeContributingEvents { get; set; }

        [JsonPropertyName("includedContributingEventLimit")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? IncludedContributingEventLimit { get; set; }

        /// <summary>
        /// Seq does not return the values of sensitive settings, so they appear here without one.
        /// </summary>
        [JsonPropertyName("appSettingOverrides")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IDictionary<string, string?>? AppSettingOverrides { get; set; }

    }

}
