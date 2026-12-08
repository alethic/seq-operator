using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator
{

    /// <summary>
    /// A reference to an object in Seq, such as a signal or an app: either the resource of the operator that manages it,
    /// by <see cref="Name"/> and optionally <see cref="Namespace"/>, or the object itself, by its <see cref="Id"/> in
    /// Seq. A resource must belong to the same Seq instance as the one referencing it. Set exactly one of
    /// <see cref="Name"/> and <see cref="Id"/>.
    /// </summary>
    public class V1EntityReference
    {

        /// <summary>
        /// The namespace of the resource. Defaults to the namespace of the resource referencing it. Only with
        /// <see cref="Name"/>.
        /// </summary>
        [JsonPropertyName("namespace")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Namespace { get; set; }

        /// <summary>
        /// The name of the resource.
        /// </summary>
        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Name { get; set; }

        /// <summary>
        /// The ID of the object in Seq, such as <c>signal-m33301</c>, for one no resource of the operator manages.
        /// </summary>
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the reference, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="path">Where the reference is in the spec, for the message.</param>
        /// <returns></returns>
        public string? Validate(string path)
        {
            if ((Name is null) == (Id is null))
                return $"{path} must set exactly one of name and id";

            if (Name is not null && string.IsNullOrWhiteSpace(Name))
                return $"{path}.name is empty";

            if (Id is not null && string.IsNullOrWhiteSpace(Id))
                return $"{path}.id is empty";

            if (Id is not null && Namespace is not null)
                return $"{path}.namespace goes only with name";

            if (Namespace is not null && string.IsNullOrWhiteSpace(Namespace))
                return $"{path}.namespace is empty";

            return null;
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return Id ?? $"{Namespace}/{Name}";
        }

    }

}
