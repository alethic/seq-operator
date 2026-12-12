using Alethic.Seq.Operator.Workspaces;

using KubeOps.Abstractions.Reconciliation.Controller;

namespace Alethic.Seq.Operator.Finalizers
{

    /// <summary>
    /// Finalizes <see cref="V1Workspace"/>, writing <c>seq.k8s.datalust.co/workspacefinalizer</c> into
    /// <c>metadata.finalizers</c>. The name carries no API version deliberately; see
    /// <see cref="EntityFinalizers"/>.
    /// </summary>
    public class WorkspaceFinalizer : EntityFinalizerBase<V1Workspace>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="controller"></param>
        public WorkspaceFinalizer(IEntityController<V1Workspace> controller) :
            base(controller)
        {

        }

    }

}
