using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Apps
{

    /// <summary>
    /// A setting a Seq app defines.
    /// </summary>
    public class V1AppSettingDefinition
    {

        /// <summary>
        /// The unique name identifying the setting, by which an app instance sets it.
        /// </summary>
        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Name { get; set; }

        /// <summary>
        /// A friendly, descriptive name of the setting.
        /// </summary>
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

        /// <summary>
        /// Whether an app instance may leave the setting without a value.
        /// </summary>
        [JsonPropertyName("isOptional")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsOptional { get; set; }

        /// <summary>
        /// A long-form description of the setting, if it has one.
        /// </summary>
        [JsonPropertyName("helpText")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? HelpText { get; set; }

        /// <summary>
        /// The programming or markup language the value of the setting is written in, if it holds code.
        /// </summary>
        [JsonPropertyName("syntax")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Syntax { get; set; }

        /// <summary>
        /// The values the setting is limited to, if it is.
        /// </summary>
        [JsonPropertyName("allowedValues")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1AppSettingAllowedValue>? AllowedValues { get; set; }

    }

    /// <summary>
    /// One of the values an <see cref="V1AppSettingDefinition"/> is limited to.
    /// </summary>
    public class V1AppSettingAllowedValue
    {

        /// <summary>
        /// The value the setting may take.
        /// </summary>
        [JsonPropertyName("value")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Value { get; set; }

        /// <summary>
        /// A description of the value, which Seq shows as its label in place of the value itself.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

    }

}
