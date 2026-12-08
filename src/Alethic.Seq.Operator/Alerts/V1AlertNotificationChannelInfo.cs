using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// A notification channel of an alert, as Seq reports it.
    /// </summary>
    public class V1AlertNotificationChannelInfo
    {

        /// <summary>
        /// The ID of the channel in Seq. Seq keeps it while the channel in the same position sends to the same app
        /// instance.
        /// </summary>
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; set; }

        /// <summary>
        /// The ID of the app instance in Seq that receives the notifications, such as <c>appinstance-123</c>.
        /// </summary>
        [JsonPropertyName("appInstanceId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AppInstanceId { get; set; }

        /// <summary>
        /// The title or subject of the notification. Seq uses one based on the alert's title if not set.
        /// </summary>
        [JsonPropertyName("message")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Message { get; set; }

        /// <summary>
        /// If <c>true</c>, notifications include a sample of the events that triggered the alert.
        /// </summary>
        [JsonPropertyName("includeContributingEvents")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IncludeContributingEvents { get; set; }

        /// <summary>
        /// The most contributing events to include, when <see cref="IncludeContributingEvents"/> is <c>true</c>.
        /// </summary>
        [JsonPropertyName("includedContributingEventLimit")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? IncludedContributingEventLimit { get; set; }

        /// <summary>
        /// The overrides that have a value. Values read from a Secret, and those Seq does not return, show as
        /// <c>&lt;set&gt;</c>.
        /// </summary>
        [JsonPropertyName("appSettingOverrides")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IDictionary<string, string?>? AppSettingOverrides { get; set; }

    }

}
