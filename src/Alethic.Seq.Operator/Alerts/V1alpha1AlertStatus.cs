using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Alerts
{

    /// <remarks>
    /// Frozen as v1alpha1 was released: never change it. v1 has grown since, and the conversion webhook carries what
    /// v1alpha1 cannot hold; see <see cref="Conversion.V1alpha1Conversion"/>.
    /// </remarks>
    public class V1alpha1AlertStatus : V1InstanceEntityStatus<V1alpha1AlertInfo>
    {

        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("info")]
        public V1alpha1AlertInfo? Info { get; set; }

        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
