using Alethic.Seq.Operator.Dashboards;

using KubeOps.Abstractions.Reconciliation.Controller;

namespace Alethic.Seq.Operator.Finalizers
{

    /// <summary>
    /// Finalizes <see cref="V1Dashboard"/>, writing <c>seq.k8s.datalust.co/dashboardfinalizer</c> into
    /// <c>metadata.finalizers</c>. The name carries no API version deliberately; see
    /// <see cref="EntityFinalizers"/>.
    /// </summary>
    public class DashboardFinalizer : EntityFinalizerBase<V1Dashboard>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="controller"></param>
        public DashboardFinalizer(IEntityController<V1Dashboard> controller) :
            base(controller)
        {

        }

    }

}
