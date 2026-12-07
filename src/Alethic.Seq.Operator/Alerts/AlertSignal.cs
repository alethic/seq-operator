using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// A signal limiting the events an alert considers. Set exactly one of <see cref="Id"/> and <see cref="SignalRef"/>.
    /// </summary>
    public class AlertSignal
    {

        /// <summary>
        /// The ID of a signal in Seq, such as <c>signal-m33302</c>.
        /// </summary>
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; set; }

        /// <summary>
        /// A Signal resource for the same Seq instance. The alert waits until the Signal has been created in Seq.
        /// </summary>
        [JsonPropertyName("signalRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SignalReference? SignalRef { get; set; }

    }

}
