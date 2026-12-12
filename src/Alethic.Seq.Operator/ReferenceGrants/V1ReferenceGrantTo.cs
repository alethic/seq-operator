using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.ReferenceGrants
{

    /// <summary>
    /// Resources in the namespace of a ReferenceGrant that it lets be referenced: those of a kind, one by name or all.
    /// </summary>
    public class V1ReferenceGrantTo
    {

        /// <summary>
        /// The kind of the referenced resources, such as <c>Signal</c> or <c>AppInstance</c>.
        /// </summary>
        [JsonPropertyName("kind")]
        [Required]
        [Length(1, -1)]
        public string? Kind { get; set; }

        /// <summary>
        /// The name of the referenced resource. Every resource of the kind in the namespace if left out.
        /// </summary>
        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        [Length(1, -1)]
        public string? Name { get; set; }

    }

}
