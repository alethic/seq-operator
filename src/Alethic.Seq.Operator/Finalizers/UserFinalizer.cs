using Alethic.Seq.Operator.Users;

using KubeOps.Abstractions.Reconciliation.Controller;

namespace Alethic.Seq.Operator.Finalizers
{

    /// <summary>
    /// Finalizes <see cref="V1User"/>, writing <c>seq.k8s.datalust.co/userfinalizer</c> into
    /// <c>metadata.finalizers</c>. The name carries no API version deliberately; see
    /// <see cref="EntityFinalizers"/>.
    /// </summary>
    public class UserFinalizer : EntityFinalizerBase<V1User>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="controller"></param>
        public UserFinalizer(IEntityController<V1User> controller) :
            base(controller)
        {

        }

    }

}
