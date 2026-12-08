using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Signals
{

    /// <summary>
    /// The status of a <see cref="V1Signal"/>: the ID of the signal in Seq, what Seq holds for it, and the conditions
    /// of the resource.
    /// </summary>
    public class V1SignalStatus : V1InstanceEntityStatus<V1SignalInfo>
    {

        /// <inheritdoc />
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("instanceUid")]
        public string? InstanceUid { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("info")]
        public V1SignalInfo? Info { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
