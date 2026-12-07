using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Apps
{

    /// <summary>
    /// A setting a Seq app defines.
    /// </summary>
    public class AppSettingDefinition
    {

        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Name { get; set; }

        [JsonPropertyName("displayName")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? DisplayName { get; set; }

        /// <summary>
        /// The type of the setting, such as <c>Text</c>, <c>LongText</c>, <c>Integer</c>, <c>Checkbox</c> or
        /// <c>Password</c>.
        /// </summary>
        [JsonPropertyName("type")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Type { get; set; }

        [JsonPropertyName("isOptional")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsOptional { get; set; }

        [JsonPropertyName("helpText")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? HelpText { get; set; }

        [JsonPropertyName("syntax")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Syntax { get; set; }

        /// <summary>
        /// The values the setting is limited to, if it is.
        /// </summary>
        [JsonPropertyName("allowedValues")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<AppSettingAllowedValue>? AllowedValues { get; set; }

    }

    /// <summary>
    /// One of the values an <see cref="AppSettingDefinition"/> is limited to.
    /// </summary>
    public class AppSettingAllowedValue
    {

        [JsonPropertyName("value")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Value { get; set; }

        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

    }

}
