using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Alerts
{

    /// <remarks>
    /// Frozen as v1alpha1 was released: never change it. v1 has grown since, and the conversion webhook carries what
    /// v1alpha1 cannot hold; see <see cref="Conversion.V1alpha1Conversion"/>.
    /// </remarks>
    public class V1alpha1AlertConf
    {

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

    }

}
