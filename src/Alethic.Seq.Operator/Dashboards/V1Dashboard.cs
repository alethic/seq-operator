using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// A dashboard in a Seq instance, managed by the operator.
    /// </summary>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1", Kind = "Dashboard")]
    [StorageVersion]
    [KubernetesEntityShortNames("seqdashboard")]
    public partial class V1Dashboard :
        CustomKubernetesEntity<V1DashboardSpec, V1DashboardStatus>,
        V1InstanceEntity<V1DashboardSpec, V1DashboardStatus, V1DashboardConf, V1DashboardInfo>
    {

    }

}
