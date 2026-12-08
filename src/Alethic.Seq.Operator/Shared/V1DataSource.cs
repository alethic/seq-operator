namespace Alethic.Seq.Operator.Shared
{

    /// <summary>
    /// The storage in Seq's telemetry database that a query reads.
    /// </summary>
    public enum V1DataSource
    {

        /// <summary>
        /// The <c>stream</c>, which holds log events and trace spans.
        /// </summary>
        Stream,

        /// <summary>
        /// The <c>series</c>, which holds metrics.
        /// </summary>
        Series,

    }

}
