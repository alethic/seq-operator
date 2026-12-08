using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// A Seq app instance that receives an alert's notifications. Fields left out keep their value in Seq, as long as
    /// the channel in the same position already sends to the same app instance.
    /// </summary>
    public class V1AlertNotificationChannel
    {

        /// <summary>
        /// The app instance: an AppInstance resource, or an app instance in Seq by its ID, such as
        /// <c>appinstance-123</c>. Required.
        /// </summary>
        [JsonPropertyName("appInstanceRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1EntityReference? AppInstanceRef { get; set; }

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
        /// App settings that take the place of the app instance's own when it sends this alert's notifications. The app
        /// instance must list each of them in its <c>invocationOverridableSettings</c>.
        /// </summary>
        [JsonPropertyName("appSettingOverrides")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1AppSetting>? AppSettingOverrides { get; set; }

    }

}
