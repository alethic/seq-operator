using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.ApiKey;
using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.AppInstances
{

    /// <summary>
    /// The app instance settings the operator writes to Seq. A field left out is not changed in Seq, and when the
    /// instance is created it keeps the default the app gives it. A list that is set replaces the list in Seq; an empty
    /// list clears it.
    /// </summary>
    public class AppInstanceConf
    {

        /// <summary>
        /// The App resource this is an instance of. Cannot change once the instance is created.
        /// </summary>
        [JsonPropertyName("appRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1EntityReference? AppRef { get; set; }

        /// <summary>
        /// The ID of the app in Seq this is an instance of, such as <c>hostedapp-20</c>. Cannot change once the instance
        /// is created.
        /// </summary>
        [JsonPropertyName("appId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AppId { get; set; }

        /// <summary>
        /// A friendly, human-readable title for the instance. Required to create the instance.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// The values of the app's settings. When set, these are all the settings the instance has: any setting left out
        /// is cleared.
        /// </summary>
        [JsonPropertyName("settings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<AppSetting>? Settings { get; set; }

        /// <summary>
        /// The settings an alert may override for the notifications it sends to this instance.
        /// </summary>
        [JsonPropertyName("invocationOverridableSettings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? InvocationOverridableSettings { get; set; }

        /// <summary>
        /// Whether users may send events to the instance by hand.
        /// </summary>
        [JsonPropertyName("acceptDirectInvocation")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? AcceptDirectInvocation { get; set; }

        /// <summary>
        /// Whether alerts may send notifications to the instance.
        /// </summary>
        [JsonPropertyName("acceptPrivilegedInvocation")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? AcceptPrivilegedInvocation { get; set; }

        /// <summary>
        /// Whether events are sent to the instance as they arrive, limited by <see cref="StreamedSignalExpression"/>.
        /// </summary>
        [JsonPropertyName("acceptStreamedEvents")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? AcceptStreamedEvents { get; set; }

        /// <summary>
        /// The signals limiting the events streamed to the instance.
        /// </summary>
        [JsonPropertyName("streamedSignalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SignalExpression? StreamedSignalExpression { get; set; }

        /// <summary>
        /// How long after an event is sent to the instance that further events are held back, as a .NET
        /// <see cref="System.TimeSpan"/> (<c>d.hh:mm:ss</c>).
        /// </summary>
        [JsonPropertyName("suppressionTime")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SuppressionTime { get; set; }

        /// <summary>
        /// How many events are sent to the instance in each suppression window.
        /// </summary>
        [JsonPropertyName("eventsPerSuppressionWindow")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? EventsPerSuppressionWindow { get; set; }

        /// <summary>
        /// How the events an input app brings into Seq are treated.
        /// </summary>
        [JsonPropertyName("inputSettings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ApiKeyInputSettings? InputSettings { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the configuration, or <c>null</c> if there is none. Checks
        /// only what can be checked without Kubernetes or Seq.
        /// </summary>
        /// <returns></returns>
        public string? Validate()
        {
            if (AppRef is not null && AppId is not null)
                return "set at most one of appRef and appId";

            if (AppRef is not null && string.IsNullOrWhiteSpace(AppRef.Name))
                return "appRef has no name";

            if (AppId is not null && string.IsNullOrWhiteSpace(AppId))
                return "appId is empty";

            if (AppSetting.Validate(Settings, "settings") is string settingsMessage)
                return settingsMessage;

            if (InvocationOverridableSettings is not null)
                for (var i = 0; i < InvocationOverridableSettings.Count; i++)
                    if (string.IsNullOrWhiteSpace(InvocationOverridableSettings[i]))
                        return $"invocationOverridableSettings[{i}] is empty";

            if (StreamedSignalExpression?.Validate("streamedSignalExpression") is string signalMessage)
                return signalMessage;

            if (SuppressionTime is not null && (SeqApiMapping.TryParseTimeSpan(SuppressionTime, out var suppressionTime) == false || suppressionTime < System.TimeSpan.Zero))
                return $"suppressionTime '{SuppressionTime}' is not a time span, such as 00:01:00";

            if (EventsPerSuppressionWindow is < 0)
                return "eventsPerSuppressionWindow cannot be negative";

            return null;
        }

    }

}
