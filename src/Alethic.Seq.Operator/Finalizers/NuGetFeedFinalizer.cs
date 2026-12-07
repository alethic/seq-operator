using Alethic.Seq.Operator.NuGetFeeds;

using KubeOps.Abstractions.Reconciliation.Controller;

namespace Alethic.Seq.Operator.Finalizers
{

    /// <summary>
    /// Finalizes <see cref="V1NuGetFeed"/>, writing <c>seq.k8s.datalust.co/nugetfeedfinalizer</c> into
    /// <c>metadata.finalizers</c>. The name carries no API version deliberately; see
    /// <see cref="EntityFinalizers"/>.
    /// </summary>
    public class NuGetFeedFinalizer : EntityFinalizerBase<V1NuGetFeed>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="controller"></param>
        public NuGetFeedFinalizer(IEntityController<V1NuGetFeed> controller) :
            base(controller)
        {

        }

    }

}
