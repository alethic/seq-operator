using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// The alert settings the operator writes to Seq, in the schema of <c>v1alpha1</c>: the counterpart of
    /// <see cref="V1AlertConf"/>.
    /// </summary>
    /// <remarks>
    /// Frozen as v1alpha1 was released: never change it. v1 has grown since; the conversion webhook converts between
    /// the two.
    /// </remarks>
    public class V1alpha1AlertConf
    {

        /// <summary>
        /// A friendly, human-readable title for the alert.
        /// </summary>
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        /// <summary>
        /// An optional long-form description of the alert.
        /// </summary>
        [JsonPropertyName("description")]
        public string? Description { get; set; }

    }

}
