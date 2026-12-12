using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// The alert settings the operator writes to Seq. A field left out is not changed in Seq. A list that is set replaces
    /// the list in Seq; an empty list clears it.
    /// </summary>
    public class V1AlertConf
    {

        /// <summary>
        /// A friendly, human-readable title for the alert.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// An optional long-form description of the alert.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// If <c>true</c>, the alert can only be modified by users with the Project permission.
        /// </summary>
        [JsonPropertyName("protected")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Protected { get; set; }

        /// <summary>
        /// If <c>true</c>, the alert is not checked and sends no notifications.
        /// </summary>
        [JsonPropertyName("disabled")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Disabled { get; set; }

        /// <summary>
        /// The storage the alert queries: <c>Stream</c>, the log events and trace spans, which is Seq's default, or
        /// <c>Series</c>, the metrics.
        /// </summary>
        [JsonPropertyName("dataSource")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DataSource? DataSource { get; set; }

        /// <summary>
        /// Lateral joins applied to the data source, such as to <c>unnest(@Resource)</c>. A list that is set replaces
        /// the joins Seq has; an empty list clears them.
        /// </summary>
        [JsonPropertyName("joins")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1Join>? Joins { get; set; }

        /// <summary>
        /// The signals limiting the events the alert considers. <c>{}</c> means no signals.
        /// </summary>
        [JsonPropertyName("signalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SignalExpression? SignalExpression { get; set; }

        /// <summary>
        /// An optional where clause limiting the events the alert considers.
        /// </summary>
        [JsonPropertyName("where")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Where { get; set; }

        /// <summary>
        /// Groupings applied to the events, in addition to the time grouping.
        /// </summary>
        [JsonPropertyName("groupBy")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1AlertGroupingColumn>? GroupBy { get; set; }

        /// <summary>
        /// The interval over which the alert condition is measured, as a duration such as <c>1m</c> or <c>5m</c>, written
        /// the way Kubernetes writes durations (see <see cref="Durations"/>).
        /// </summary>
        [JsonPropertyName("timeGrouping")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? TimeGrouping { get; set; }

        /// <summary>
        /// The measurements tested by the alert condition.
        /// </summary>
        [JsonPropertyName("select")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1AlertSelectColumn>? Select { get; set; }

        /// <summary>
        /// The alert condition: a having clause over the measurements in <see cref="Select"/>.
        /// </summary>
        [JsonPropertyName("having")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Having { get; set; }

        /// <summary>
        /// The level of the notifications the alert sends.
        /// </summary>
        [JsonPropertyName("notificationLevel")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1LogEventLevel? NotificationLevel { get; set; }

        /// <summary>
        /// Properties attached to the notifications the alert sends, by name. A value may be any JSON value: a string,
        /// number, boolean, null, object or array.
        /// </summary>
        [JsonPropertyName("notificationProperties")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        [PreserveUnknownFields]
        public IDictionary<string, JsonNode?>? NotificationProperties { get; set; }

        /// <summary>
        /// The Seq apps that receive the alert's notifications.
        /// </summary>
        [JsonPropertyName("notificationChannels")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1AlertNotificationChannel>? NotificationChannels { get; set; }

        /// <summary>
        /// How long after the alert triggers that no further notifications are sent, as a duration such as <c>1h</c> or
        /// <c>30m</c>, written the way Kubernetes writes durations (see <see cref="Durations"/>). <c>0s</c> sends every
        /// notification.
        /// </summary>
        [JsonPropertyName("suppressionTime")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SuppressionTime { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the configuration, or <c>null</c> if there is none. Checks
        /// only what can be checked without Kubernetes or Seq.
        /// </summary>
        /// <returns></returns>
        public string? Validate()
        {
            if (TimeGrouping is not null && (Durations.TryParse(TimeGrouping, out var timeGrouping) == false || timeGrouping <= TimeSpan.Zero))
                return $"timeGrouping '{TimeGrouping}' is not a positive duration, such as 1m or 5m";

            if (SuppressionTime is not null && (Durations.TryParse(SuppressionTime, out var suppressionTime) == false || suppressionTime < TimeSpan.Zero))
                return $"suppressionTime '{SuppressionTime}' is not a duration, such as 1h or 30m";

            if (SignalExpression?.Validate("signalExpression") is string signalMessage)
                return signalMessage;

            if (V1Join.Validate(Joins, "joins") is string joinMessage)
                return joinMessage;

            if (GroupBy is not null)
                for (var i = 0; i < GroupBy.Count; i++)
                    if (string.IsNullOrWhiteSpace(GroupBy[i]?.Value))
                        return $"groupBy[{i}] has no value";

            if (Select is not null)
                for (var i = 0; i < Select.Count; i++)
                    if (string.IsNullOrWhiteSpace(Select[i]?.Value))
                        return $"select[{i}] has no value";

            if (NotificationChannels is not null)
            {
                for (var i = 0; i < NotificationChannels.Count; i++)
                {
                    var channel = NotificationChannels[i];
                    if (channel?.AppInstanceRef is null)
                        return $"notificationChannels[{i}].appInstanceRef is required";
                    if (channel.AppInstanceRef.Validate($"notificationChannels[{i}].appInstanceRef") is string referenceMessage)
                        return referenceMessage;
                    if (channel.IncludedContributingEventLimit is < 0)
                        return $"notificationChannels[{i}].includedContributingEventLimit cannot be negative";
                    if (V1AppSetting.Validate(channel.AppSettingOverrides, $"notificationChannels[{i}].appSettingOverrides") is string overridesMessage)
                        return overridesMessage;
                }
            }

            return null;
        }

    }

}
