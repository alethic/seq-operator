using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// How the measurements of a chart query are drawn. In a spec, a field left out keeps its value in Seq.
    /// </summary>
    public class V1DashboardMeasurementDisplayStyle
    {

        /// <summary>
        /// The kind of chart. Seq's default is <c>Line</c>.
        /// </summary>
        [JsonPropertyName("type")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DashboardMeasurementDisplayType? Type { get; set; }

        /// <summary>
        /// For a line chart, whether the area under the line is filled. Seq's default is <c>false</c>.
        /// </summary>
        [JsonPropertyName("lineFillToZeroY")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? LineFillToZeroY { get; set; }

        /// <summary>
        /// For a line chart, whether the points along the line are marked. Seq's default is <c>true</c>.
        /// </summary>
        [JsonPropertyName("lineShowMarkers")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? LineShowMarkers { get; set; }

        /// <summary>
        /// For a bar chart, whether the sum of all the bars is shown as an overlay. Seq's default is <c>false</c>.
        /// </summary>
        [JsonPropertyName("barOverlaySum")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? BarOverlaySum { get; set; }

        /// <summary>
        /// For a heatmap, whether the scale is logarithmic. Seq's default is <c>false</c>.
        /// </summary>
        [JsonPropertyName("useLogarithmicScale")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? UseLogarithmicScale { get; set; }

        /// <summary>
        /// For a chart with a legend, whether the legend is hidden. Seq's default is <c>false</c>.
        /// </summary>
        [JsonPropertyName("suppressLegend")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? SuppressLegend { get; set; }

        /// <summary>
        /// The colors the measurements are drawn in. Seq's default is <c>Default</c>.
        /// </summary>
        [JsonPropertyName("palette")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DashboardMeasurementDisplayPalette? Palette { get; set; }

    }

}
