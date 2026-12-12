using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Workspaces
{

    /// <summary>
    /// A shared workspace in a Seq instance, a collection of signals, SQL queries, dashboards and metrics views that focuses the Seq UI on one context, managed by the operator.
    /// </summary>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1", Kind = "Workspace")]
    [StorageVersion]
    [KubernetesEntityShortNames("seqworkspace")]
    public partial class V1Workspace :
        CustomKubernetesEntity<V1WorkspaceSpec, V1WorkspaceStatus>,
        V1InstanceEntity<V1WorkspaceSpec, V1WorkspaceStatus, V1WorkspaceConf, V1WorkspaceInfo>
    {

    }

}
