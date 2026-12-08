using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.ApiKey;

namespace Alethic.Seq.Operator.AppInstances
{

    /// <summary>
    /// The app instance as Seq holds it, mirrored in the status of an AppInstance resource.
    /// </summary>
    public class AppInstanceInfo
    {

        /// <summary>
        /// The ID of the app in Seq this is an instance of, such as <c>hostedapp-20</c>.
        /// </summary>
        [JsonPropertyName("appId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AppId { get; set; }

        /// <summary>
        /// The name of the app this is an instance of.
        /// </summary>
        [JsonPropertyName("appName")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AppName { get; set; }

        /// <summary>
        /// A friendly, human-readable title for the instance.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// Whether the app is an input, which brings events into Seq rather than acting on them.
        /// </summary>
        [JsonPropertyName("isInput")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsInput { get; set; }

        /// <summary>
        /// The settings that have a value. Values read from a Secret, and those Seq does not return, show as
        /// <c>&lt;set&gt;</c>.
        /// </summary>
        [JsonPropertyName("settings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IDictionary<string, string?>? Settings { get; set; }

        /// <summary>
        /// The settings an alert may override for the notifications it sends to this instance.
        /// </summary>
        [JsonPropertyName("invocationOverridableSettings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? InvocationOverridableSettings { get; set; }

        /// <summary>
        /// Whether regular users may send events to the instance by hand, and use it as the target of alert
        /// notifications.
        /// </summary>
        [JsonPropertyName("acceptDirectInvocation")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? AcceptDirectInvocation { get; set; }

        /// <summary>
        /// Whether administrative users may invoke the instance by hand or through alerts. Seq decides this, generally
        /// from whether the app is an input; it cannot be set.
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
        /// The signals limiting the events streamed to the instance, in Seq's notation: <c>,</c> is an intersection and
        /// <c>~</c> a union.
        /// </summary>
        [JsonPropertyName("streamedSignalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? StreamedSignalExpression { get; set; }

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
        /// How the events an input app brings into Seq are treated. Shown only for an instance of an input app.
        /// </summary>
        [JsonPropertyName("inputSettings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ApiKeyInputSettings? InputSettings { get; set; }

    }

}
