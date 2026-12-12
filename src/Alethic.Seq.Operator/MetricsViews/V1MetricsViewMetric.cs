using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.MetricsViews
{

    /// <summary>
    /// A metric, as Seq identifies it: by its name and, where samples of the same name differ in them, its kind and
    /// unit.
    /// </summary>
    public class V1MetricsViewMetric
    {

        /// <summary>
        /// The name of the metric, as an accessor such as <c>http.server.request.duration</c>. Required.
        /// </summary>
        [JsonPropertyName("accessor")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Accessor { get; set; }

        /// <summary>
        /// The human-readable name of the metric. Defaults to the accessor.
        /// </summary>
        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Name { get; set; }

        /// <summary>
        /// The kind of data the metric records: <c>Sum</c>, <c>Gauge</c> or <c>Histogram</c>, as Seq writes them; these
        /// three are accepted in any case. Required.
        /// </summary>
        [JsonPropertyName("kind")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Kind { get; set; }

        /// <summary>
        /// The unit of the metric's samples, such as <c>s</c> or <c>By</c>.
        /// </summary>
        [JsonPropertyName("unit")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Unit { get; set; }

        /// <summary>
        /// A description of the metric.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

    }

}
