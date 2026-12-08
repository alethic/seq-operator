using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// A measurement a chart query takes: a column it selects.
    /// </summary>
    public class V1DashboardChartMeasurement
    {

        /// <summary>
        /// The label of the measurement, shown in the chart's legend. Required: Seq refuses a measurement without one.
        /// </summary>
        [JsonPropertyName("label")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Label { get; set; }

        /// <summary>
        /// The expression measured, such as <c>count(*)</c>. Required.
        /// </summary>
        [JsonPropertyName("value")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Value { get; set; }

    }

}
