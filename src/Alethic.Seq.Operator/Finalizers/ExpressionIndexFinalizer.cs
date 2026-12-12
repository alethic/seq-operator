using Alethic.Seq.Operator.ExpressionIndexes;

using KubeOps.Abstractions.Reconciliation.Controller;

namespace Alethic.Seq.Operator.Finalizers
{

    /// <summary>
    /// Finalizes <see cref="V1ExpressionIndex"/>, writing <c>seq.k8s.datalust.co/expressionindexfinalizer</c> into
    /// <c>metadata.finalizers</c>. The name carries no API version deliberately; see
    /// <see cref="EntityFinalizers"/>.
    /// </summary>
    public class ExpressionIndexFinalizer : EntityFinalizerBase<V1ExpressionIndex>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="controller"></param>
        public ExpressionIndexFinalizer(IEntityController<V1ExpressionIndex> controller) :
            base(controller)
        {

        }

    }

}
