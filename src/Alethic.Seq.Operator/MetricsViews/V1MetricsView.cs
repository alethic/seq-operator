using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.MetricsViews
{

    /// <summary>
    /// A shared view in the Metrics screen of a Seq instance, managed by the operator.
    /// </summary>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1", Kind = "MetricsView")]
    [StorageVersion]
    [KubernetesEntityShortNames("seqmetricsview")]
    public partial class V1MetricsView :
        CustomKubernetesEntity<V1MetricsViewSpec, V1MetricsViewStatus>,
        V1InstanceEntity<V1MetricsViewSpec, V1MetricsViewStatus, V1MetricsViewConf, V1MetricsViewInfo>
    {

    }

}
