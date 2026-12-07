using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// The alert settings the operator writes to Seq. A field left out is not changed in Seq. A list that is set replaces
    /// the list in Seq; an empty list clears it.
    /// </summary>
    public class AlertConf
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
        [JsonPropertyName("isProtected")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsProtected { get; set; }

        /// <summary>
        /// If <c>true</c>, the alert is not checked and sends no notifications.
        /// </summary>
        [JsonPropertyName("isDisabled")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsDisabled { get; set; }

        /// <summary>
        /// Signals limiting the events the alert considers. An event must match every signal listed.
        /// </summary>
        [JsonPropertyName("signals")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<AlertSignal>? Signals { get; set; }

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
        public IList<AlertGroupingColumn>? GroupBy { get; set; }

        /// <summary>
        /// The interval over which the alert condition is measured, as a .NET <see cref="TimeSpan"/> (<c>d.hh:mm:ss</c>).
        /// </summary>
        [JsonPropertyName("timeGrouping")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? TimeGrouping { get; set; }

        /// <summary>
        /// The measurements tested by the alert condition.
        /// </summary>
        [JsonPropertyName("select")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<AlertSelectColumn>? Select { get; set; }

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
        public LogEventLevel? NotificationLevel { get; set; }

        /// <summary>
        /// Properties attached to the notifications the alert sends.
        /// </summary>
        [JsonPropertyName("notificationProperties")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IDictionary<string, string?>? NotificationProperties { get; set; }

        /// <summary>
        /// The Seq apps that receive the alert's notifications.
        /// </summary>
        [JsonPropertyName("notificationChannels")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<AlertNotificationChannel>? NotificationChannels { get; set; }

        /// <summary>
        /// How long after the alert triggers that no further notifications are sent, as a .NET <see cref="TimeSpan"/>
        /// (<c>d.hh:mm:ss</c>).
        /// </summary>
        [JsonPropertyName("suppressionTime")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SuppressionTime { get; set; }

        /// <summary>
        /// Parses a <see cref="TimeSpan"/> as written in the spec.
        /// </summary>
        /// <param name="value"></param>
        /// <param name="result"></param>
        /// <returns></returns>
        internal static bool TryParseTimeSpan(string value, out TimeSpan result) => TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out result);

        /// <summary>
        /// Returns a description of the first problem with the configuration, or <c>null</c> if there is none. Checks
        /// only what can be checked without Kubernetes or Seq.
        /// </summary>
        /// <returns></returns>
        public string? Validate()
        {
            if (TimeGrouping is not null && (TryParseTimeSpan(TimeGrouping, out var timeGrouping) == false || timeGrouping <= TimeSpan.Zero))
                return $"timeGrouping '{TimeGrouping}' is not a positive time span, such as 00:01:00";

            if (SuppressionTime is not null && (TryParseTimeSpan(SuppressionTime, out var suppressionTime) == false || suppressionTime < TimeSpan.Zero))
                return $"suppressionTime '{SuppressionTime}' is not a time span, such as 01:00:00";

            if (Signals is not null)
            {
                for (var i = 0; i < Signals.Count; i++)
                {
                    var signal = Signals[i];
                    if (signal is null || (signal.Id is null) == (signal.SignalRef is null))
                        return $"signals[{i}] must set exactly one of id and signalRef";
                    if (signal.Id is not null && string.IsNullOrWhiteSpace(signal.Id))
                        return $"signals[{i}].id is empty";
                    if (signal.SignalRef is not null && string.IsNullOrWhiteSpace(signal.SignalRef.Name))
                        return $"signals[{i}].signalRef has no name";
                }
            }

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
                    if (channel is null || (channel.AppInstanceId is null) == (channel.AppInstanceTitle is null))
                        return $"notificationChannels[{i}] must set exactly one of appInstanceId and appInstanceTitle";
                    if (string.IsNullOrWhiteSpace(channel.AppInstanceId ?? channel.AppInstanceTitle))
                        return $"notificationChannels[{i}] names an empty app instance";
                    if (channel.IncludedContributingEventLimit is < 0)
                        return $"notificationChannels[{i}].includedContributingEventLimit cannot be negative";
                }
            }

            return null;
        }

    }

}
