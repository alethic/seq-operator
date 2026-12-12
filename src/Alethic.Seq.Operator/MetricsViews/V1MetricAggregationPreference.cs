namespace Alethic.Seq.Operator.MetricsViews
{

    /// <summary>
    /// The aggregate shown when a metric is aggregated by time interval for display.
    /// </summary>
    public enum V1MetricAggregationPreference
    {

        /// <summary>
        /// The total count of observed values.
        /// </summary>
        Total,

        /// <summary>
        /// The sum of all observed values.
        /// </summary>
        Sum,

        /// <summary>
        /// The counts of values falling in each histogram bucket.
        /// </summary>
        BucketSum,

        /// <summary>
        /// The smallest observed value.
        /// </summary>
        Min,

        /// <summary>
        /// The mean of the observed values.
        /// </summary>
        Mean,

        /// <summary>
        /// The largest observed value.
        /// </summary>
        Max,

        /// <summary>
        /// The values greater than a percentage of all other observed values.
        /// </summary>
        Percentiles,

    }

}
