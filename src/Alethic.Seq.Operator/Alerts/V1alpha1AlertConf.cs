using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Alerts
{

    /// <remarks>
    /// Frozen as v1alpha1 was released: never change it. v1 has grown since; the conversion webhook converts between
    /// the two.
    /// </remarks>
    public class V1alpha1AlertConf
    {

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

    }

}
