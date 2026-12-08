using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceReference"/>, frozen as released.
    /// A reference to the Instance whose Seq holds an object.
    /// </summary>
    public class V1alpha1InstanceReference
    {

        /// <summary>
        /// The namespace of the Instance. Defaults to the namespace of the resource referencing it.
        /// </summary>
        [JsonPropertyName("namespace")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Namespace { get; set; }

        /// <summary>
        /// The name of the Instance.
        /// </summary>
        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        [Required]
        public string? Name { get; set; }

    }

}
