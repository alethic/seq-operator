using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.NuGetFeeds
{

    public class V1NuGetFeedStatus : V1InstanceEntityStatus<NuGetFeedInfo>
    {

        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("info")]
        public NuGetFeedInfo? Info { get; set; }

        /// <summary>
        /// A hash of the password last sent to Seq, which Seq does not return, so that a change to it is noticed.
        /// </summary>
        [JsonPropertyName("lastAppliedHash")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? LastAppliedHash { get; set; }

        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
