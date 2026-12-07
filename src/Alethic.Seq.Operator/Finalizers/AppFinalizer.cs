using Alethic.Seq.Operator.Apps;

using KubeOps.Abstractions.Reconciliation.Controller;

namespace Alethic.Seq.Operator.Finalizers
{

    /// <summary>
    /// Finalizes <see cref="V1App"/>, writing <c>seq.k8s.datalust.co/appfinalizer</c> into
    /// <c>metadata.finalizers</c>. The name carries no API version deliberately; see
    /// <see cref="EntityFinalizers"/>.
    /// </summary>
    public class AppFinalizer : EntityFinalizerBase<V1App>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="controller"></param>
        public AppFinalizer(IEntityController<V1App> controller) :
            base(controller)
        {

        }

    }

}
