using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.ReferenceGrants
{

    /// <summary>
    /// Resources a ReferenceGrant lets reference: those in a namespace, of one kind or of every kind.
    /// </summary>
    public class V1ReferenceGrantFrom
    {

        /// <summary>
        /// The namespace of the referencing resources.
        /// </summary>
        [JsonPropertyName("namespace")]
        [Required]
        [Length(1, -1)]
        public string? Namespace { get; set; }

        /// <summary>
        /// The kind of the referencing resources, such as <c>Alert</c> or <c>Workspace</c>. Every kind if left out.
        /// </summary>
        [JsonPropertyName("kind")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        [Length(1, -1)]
        public string? Kind { get; set; }

    }

}
