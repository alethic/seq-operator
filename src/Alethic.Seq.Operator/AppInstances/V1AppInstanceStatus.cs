using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.AppInstances
{

    /// <summary>
    /// The status of a <see cref="V1AppInstance"/>: the ID of the app instance in Seq, what Seq holds for it, and the
    /// conditions of the resource.
    /// </summary>
    public class V1AppInstanceStatus : V1InstanceEntityStatus<V1AppInstanceInfo>
    {

        /// <inheritdoc />
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("instanceUid")]
        public string? InstanceUid { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("info")]
        public V1AppInstanceInfo? Info { get; set; }

        /// <summary>
        /// A hash of the settings last sent to Seq, which does not return sensitive ones, so that a change to them is
        /// noticed.
        /// </summary>
        [JsonPropertyName("lastAppliedHash")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? LastAppliedHash { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
