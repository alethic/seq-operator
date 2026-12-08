namespace Alethic.Seq.Operator.Signals
{

    /// <summary>
    /// How a signal is grouped in the Seq UI.
    /// </summary>
    public enum V1SignalGrouping
    {

        /// <summary>
        /// The grouping is inferred from the filters in the signal: it is grouped only if it has a single
        /// equality-based filter.
        /// </summary>
        Inferred,

        /// <summary>
        /// The signal appears in the group its explicit group name gives.
        /// </summary>
        Explicit,

        /// <summary>
        /// The signal is never shown in a group.
        /// </summary>
        None

    }

}
