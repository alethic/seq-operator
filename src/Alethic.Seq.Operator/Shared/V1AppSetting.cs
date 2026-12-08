using System.Collections.Generic;
using System.Text.Json.Serialization;

using k8s.Models;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Shared
{

    /// <summary>
    /// The value of one setting of a Seq app, given directly or read from a Secret, like a container's environment
    /// variable. Set exactly one of <see cref="Value"/> and <see cref="ValueFrom"/>.
    /// </summary>
    public class V1AppSetting
    {

        /// <summary>
        /// The name of the setting, as the app defines it.
        /// </summary>
        [JsonPropertyName("name")]
        [Required]
        public string? Name { get; set; }

        /// <summary>
        /// The value of the setting.
        /// </summary>
        [JsonPropertyName("value")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Value { get; set; }

        /// <summary>
        /// Where to read the value of the setting from.
        /// </summary>
        [JsonPropertyName("valueFrom")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1AppSettingSource? ValueFrom { get; set; }

        /// <summary>
        /// Returns a description of the first problem with a list of settings, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="settings"></param>
        /// <param name="path">Where the list is in the spec, for the message.</param>
        /// <returns></returns>
        public static string? Validate(IList<V1AppSetting>? settings, string path)
        {
            if (settings is null)
                return null;

            var names = new HashSet<string>();

            for (var i = 0; i < settings.Count; i++)
            {
                var setting = settings[i];
                if (setting is null || string.IsNullOrWhiteSpace(setting.Name))
                    return $"{path}[{i}] has no name";

                if (names.Add(setting.Name) == false)
                    return $"{path} sets {setting.Name} more than once";

                if ((setting.Value is null) == (setting.ValueFrom is null))
                    return $"{path}[{i}] ({setting.Name}) must set exactly one of value and valueFrom";

                if (setting.ValueFrom is { } valueFrom)
                {
                    if (valueFrom.SecretKeyRef is not { } secretKeyRef)
                        return $"{path}[{i}].valueFrom ({setting.Name}) must set secretKeyRef";

                    if (string.IsNullOrWhiteSpace(secretKeyRef.Name) || string.IsNullOrWhiteSpace(secretKeyRef.Key))
                        return $"{path}[{i}].valueFrom.secretKeyRef ({setting.Name}) must set name and key";
                }
            }

            return null;
        }

    }

    /// <summary>
    /// Where the value of an <see cref="V1AppSetting"/> is read from.
    /// </summary>
    public class V1AppSettingSource
    {

        /// <summary>
        /// A key of a Secret in the namespace of the resource.
        /// </summary>
        [JsonPropertyName("secretKeyRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SecretKeySelector? SecretKeyRef { get; set; }

    }

}
