using Alethic.Seq.Operator.AppInstances;

using KubeOps.Abstractions.Reconciliation.Controller;

namespace Alethic.Seq.Operator.Finalizers
{

    /// <summary>
    /// Finalizes <see cref="V1AppInstance"/>, writing <c>seq.k8s.datalust.co/appinstancefinalizer</c> into
    /// <c>metadata.finalizers</c>. The name carries no API version deliberately; see
    /// <see cref="EntityFinalizers"/>.
    /// </summary>
    public class AppInstanceFinalizer : EntityFinalizerBase<V1AppInstance>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="controller"></param>
        public AppInstanceFinalizer(IEntityController<V1AppInstance> controller) :
            base(controller)
        {

        }

    }

}
