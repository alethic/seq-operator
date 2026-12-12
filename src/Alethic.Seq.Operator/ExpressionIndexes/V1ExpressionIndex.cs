using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.ExpressionIndexes
{

    /// <summary>
    /// An expression index in a Seq instance, which speeds up searches on the expression it indexes, managed by the operator.
    /// </summary>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1", Kind = "ExpressionIndex", PluralName = "expressionindexes")]
    [StorageVersion]
    [KubernetesEntityShortNames("seqexpressionindex")]
    public partial class V1ExpressionIndex :
        CustomKubernetesEntity<V1ExpressionIndexSpec, V1ExpressionIndexStatus>,
        V1InstanceEntity<V1ExpressionIndexSpec, V1ExpressionIndexStatus, V1ExpressionIndexConf, V1ExpressionIndexInfo>
    {

    }

}
