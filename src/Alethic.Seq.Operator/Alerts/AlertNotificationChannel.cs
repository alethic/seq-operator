using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// A Seq app instance that receives an alert's notifications. Set exactly one of <see cref="AppInstanceId"/> and
    /// <see cref="AppInstanceTitle"/>. Fields left out keep their value in Seq, as long as the channel in the same
    /// position already sends to the same app instance.
    /// </summary>
    public class AlertNotificationChannel
    {

        /// <summary>
        /// The ID of the app instance in Seq, such as <c>appinstance-123</c>.
        /// </summary>
        [JsonPropertyName("appInstanceId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AppInstanceId { get; set; }

        /// <summary>
        /// The title of the app instance in Seq. Exactly one app instance must have it.
        /// </summary>
        [JsonPropertyName("appInstanceTitle")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AppInstanceTitle { get; set; }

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
        public int? IncludedContributingEventLimit { get; set; }

        /// <summary>
        /// App settings that take the place of the app instance's own when it sends this alert's notifications.
        /// </summary>
        [JsonPropertyName("appSettingOverrides")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IDictionary<string, string?>? AppSettingOverrides { get; set; }

    }

}
