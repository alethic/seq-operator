using Alethic.Seq.Operator.NuGetFeeds;

using KubeOps.Abstractions.Reconciliation.Controller;

namespace Alethic.Seq.Operator.Finalizers
{

    public class NuGetFeedFinalizer : EntityFinalizerBase<V1NuGetFeed>
    {

        public NuGetFeedFinalizer(IEntityController<V1NuGetFeed> controller) :
            base(controller)
        {

        }

    }

}
