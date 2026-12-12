namespace Alethic.Seq.Operator.MetricsViews
{

    /// <summary>
    /// How a <see cref="V1MetricsDimensionFilter"/> applies to its dimension.
    /// </summary>
    public enum V1MetricsDimensionFilterOperator
    {

        /// <summary>
        /// Includes samples with the value.
        /// </summary>
        Include,

        /// <summary>
        /// Excludes samples with the value.
        /// </summary>
        Exclude,

        /// <summary>
        /// Includes samples with any value for the dimension.
        /// </summary>
        Has,

    }

}
