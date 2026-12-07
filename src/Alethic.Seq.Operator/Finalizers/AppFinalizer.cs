using Alethic.Seq.Operator.Apps;

using KubeOps.Abstractions.Reconciliation.Controller;

namespace Alethic.Seq.Operator.Finalizers
{

    public class AppFinalizer : EntityFinalizerBase<V1App>
    {

        public AppFinalizer(IEntityController<V1App> controller) :
            base(controller)
        {

        }

    }

}
