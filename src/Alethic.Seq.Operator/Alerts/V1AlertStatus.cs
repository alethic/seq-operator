using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// The status of an Alert resource.
    /// </summary>
    public class V1AlertStatus : V1InstanceEntityStatus<V1AlertInfo>
    {

        /// <summary>
        /// The ID of the alert in Seq, set once the operator has created or found it.
        /// </summary>
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("instanceUid")]
        public string? InstanceUid { get; set; }

        /// <summary>
        /// The alert as Seq last reported it.
        /// </summary>
        [JsonPropertyName("info")]
        public V1AlertInfo? Info { get; set; }

        /// <summary>
        /// A hash of the app setting overrides last sent to Seq, which does not return sensitive ones, so that a change
        /// to them is noticed.
        /// </summary>
        [JsonPropertyName("lastAppliedHash")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? LastAppliedHash { get; set; }

        /// <summary>
        /// The conditions of the resource: <c>Ready</c> and <c>Healthy</c>.
        /// </summary>
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
