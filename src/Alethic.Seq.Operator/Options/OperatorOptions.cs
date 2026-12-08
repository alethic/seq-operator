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

        /// <summary>
        /// DNS domain of the cluster, used to build the in-cluster address of a deployed Seq's Service, as in
        /// <c>seq.logging.svc.cluster.local</c>. Bound from <c>Seq:Operator:ClusterDomain</c>, set through the
        /// <c>Seq__Operator__ClusterDomain</c> environment variable.
        /// </summary>
        public string ClusterDomain { get; set; } = "cluster.local";

    }

}
