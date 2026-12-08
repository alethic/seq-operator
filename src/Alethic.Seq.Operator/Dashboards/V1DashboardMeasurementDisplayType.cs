namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// The kind of chart a query's measurements are drawn as.
    /// </summary>
    public enum V1DashboardMeasurementDisplayType
    {

        /// <summary>
        /// A line chart. The query must have a time axis.
        /// </summary>
        Line,

        /// <summary>
        /// A bar chart.
        /// </summary>
        Bar,

        /// <summary>
        /// A point (scatter) chart.
        /// </summary>
        Point,

        /// <summary>
        /// A single value, shown as text. The query must produce a single value.
        /// </summary>
        Value,

        /// <summary>
        /// A donut-style pie chart.
        /// </summary>
        Pie,

        /// <summary>
        /// A table of the raw values.
        /// </summary>
        Table,

        /// <summary>
        /// A heatmap.
        /// </summary>
        Heatmap,

    }

}
