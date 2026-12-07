using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.ApiKey;

namespace Alethic.Seq.Operator.AppInstances
{

    public class AppInstanceInfo
    {

        [JsonPropertyName("appId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AppId { get; set; }

        [JsonPropertyName("appName")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AppName { get; set; }

        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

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

        [JsonPropertyName("invocationOverridableSettings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? InvocationOverridableSettings { get; set; }

        [JsonPropertyName("acceptDirectInvocation")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? AcceptDirectInvocation { get; set; }

        [JsonPropertyName("acceptPrivilegedInvocation")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? AcceptPrivilegedInvocation { get; set; }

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

        [JsonPropertyName("suppressionTime")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SuppressionTime { get; set; }

        [JsonPropertyName("eventsPerSuppressionWindow")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? EventsPerSuppressionWindow { get; set; }

        [JsonPropertyName("inputSettings")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ApiKeyInputSettings? InputSettings { get; set; }

    }

}
