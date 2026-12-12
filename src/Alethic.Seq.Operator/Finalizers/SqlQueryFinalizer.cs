using Alethic.Seq.Operator.SqlQueries;

using KubeOps.Abstractions.Reconciliation.Controller;

namespace Alethic.Seq.Operator.Finalizers
{

    /// <summary>
    /// Finalizes <see cref="V1SqlQuery"/>, writing <c>seq.k8s.datalust.co/sqlqueryfinalizer</c> into
    /// <c>metadata.finalizers</c>. The name carries no API version deliberately; see
    /// <see cref="EntityFinalizers"/>.
    /// </summary>
    public class SqlQueryFinalizer : EntityFinalizerBase<V1SqlQuery>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="controller"></param>
        public SqlQueryFinalizer(IEntityController<V1SqlQuery> controller) :
            base(controller)
        {

        }

    }

}
