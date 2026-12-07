using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator
{

    /// <summary>
    /// A reference to another resource managed by the operator, such as a Signal or an App. The resource must belong to
    /// the same Seq instance as the one referencing it.
    /// </summary>
    public class V1EntityReference
    {

        /// <summary>
        /// The namespace of the resource. Defaults to the namespace of the resource referencing it.
        /// </summary>
        [JsonPropertyName("namespace")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Namespace { get; set; }

        /// <summary>
        /// The name of the resource.
        /// </summary>
        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        [Required]
        public string? Name { get; set; }

        /// <inheritdoc />
        public override string ToString()
        {
            return $"{Namespace}/{Name}";
        }

    }

}
