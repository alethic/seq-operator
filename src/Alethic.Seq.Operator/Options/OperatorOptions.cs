namespace Alethic.Seq.Operator.Options
{

    /// <summary>
    /// Settings of the operator, bound from the <c>Seq:Operator</c> configuration section, which the chart sets
    /// through <c>Seq__Operator__</c> environment variables.
    /// </summary>
    public class OperatorOptions
    {

        /// <summary>
        /// Limit the operator to resources within the specified namespace.
        /// TODO
        /// </summary>
        public string? Namespace { get; set; }

        /// <summary>
        /// Options related to reconciliation of resources.
        /// </summary>
        public ReconciliationOptions Reconciliation { get; set; } = new ReconciliationOptions();

        /// <summary>
        /// Default image path for Seq.
        /// </summary>
        public string DefaultImage { get; set; } = "datalust/seq:latest";

    }

}
