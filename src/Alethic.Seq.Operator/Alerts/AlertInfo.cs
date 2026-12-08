using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// The alert as Seq holds it, mirrored in the status of an Alert resource.
    /// </summary>
    public class AlertInfo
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
        /// The ID of the Seq user the alert belongs to, or <c>null</c> if it is shared. Alerts the operator creates are
        /// shared.
        /// </summary>
        [JsonPropertyName("ownerId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? OwnerId { get; set; }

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
        /// The signals limiting the events the alert considers, in Seq's notation: <c>,</c> is an intersection and
        /// <c>~</c> a union.
        /// </summary>
        [JsonPropertyName("signalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SignalExpression { get; set; }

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
        /// The interval over which the alert condition is measured, as a .NET <see cref="System.TimeSpan"/>
        /// (<c>d.hh:mm:ss</c>).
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
        /// Properties attached to the notifications the alert sends, by name, with their JSON values.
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
        public IList<AlertNotificationChannelInfo>? NotificationChannels { get; set; }

        /// <summary>
        /// How long after the alert triggers that no further notifications are sent, as a .NET
        /// <see cref="System.TimeSpan"/> (<c>d.hh:mm:ss</c>).
        /// </summary>
        [JsonPropertyName("suppressionTime")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SuppressionTime { get; set; }

    }

}
