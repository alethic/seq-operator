using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.AppInstances
{

    public class V1AppInstanceStatus : V1InstanceEntityStatus<AppInstanceInfo>
    {

        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("info")]
        public AppInstanceInfo? Info { get; set; }

        /// <summary>
        /// A hash of the settings last sent to Seq, which does not return sensitive ones, so that a change to them is
        /// noticed.
        /// </summary>
        [JsonPropertyName("lastAppliedHash")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? LastAppliedHash { get; set; }

        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
