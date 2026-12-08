using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// The size of a chart on a dashboard. In a spec, a field left out keeps its value in Seq.
    /// </summary>
    public class V1DashboardChartDisplayStyle
    {

        /// <summary>
        /// The most columns a chart can span: the dashboard is twelve columns wide.
        /// </summary>
        internal const int MaxWidthColumns = 12;

        /// <summary>
        /// The width of the chart, in twelfths of the dashboard's width, from 1 to 12. Seq's default is 6.
        /// </summary>
        [JsonPropertyName("widthColumns")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? WidthColumns { get; set; }

        /// <summary>
        /// The height of the chart, in rows, at least 1. Seq's default is 1.
        /// </summary>
        [JsonPropertyName("heightRows")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? HeightRows { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the display style, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="path">Where the display style is in the spec, for the message.</param>
        /// <returns></returns>
        internal string? Validate(string path)
        {
            if (WidthColumns is < 1 or > MaxWidthColumns)
                return $"{path}.widthColumns must be from 1 to {MaxWidthColumns}";

            if (HeightRows is < 1)
                return $"{path}.heightRows must be at least 1";

            return null;
        }

    }

}
