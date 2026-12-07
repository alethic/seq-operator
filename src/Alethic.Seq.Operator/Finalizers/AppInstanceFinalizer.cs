using Alethic.Seq.Operator.AppInstances;

using KubeOps.Abstractions.Reconciliation.Controller;

namespace Alethic.Seq.Operator.Finalizers
{

    public class AppInstanceFinalizer : EntityFinalizerBase<V1AppInstance>
    {

        public AppInstanceFinalizer(IEntityController<V1AppInstance> controller) :
            base(controller)
        {

        }

    }

}
