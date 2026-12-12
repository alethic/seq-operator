using Alethic.Seq.Operator.MetricsViews;

using KubeOps.Abstractions.Reconciliation.Controller;

namespace Alethic.Seq.Operator.Finalizers
{

    /// <summary>
    /// Finalizes <see cref="V1MetricsView"/>, writing <c>seq.k8s.datalust.co/metricsviewfinalizer</c> into
    /// <c>metadata.finalizers</c>. The name carries no API version deliberately; see
    /// <see cref="EntityFinalizers"/>.
    /// </summary>
    public class MetricsViewFinalizer : EntityFinalizerBase<V1MetricsView>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="controller"></param>
        public MetricsViewFinalizer(IEntityController<V1MetricsView> controller) :
            base(controller)
        {

        }

    }

}
