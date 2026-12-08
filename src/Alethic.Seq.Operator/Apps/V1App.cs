using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Apps
{

    /// <summary>
    /// A Seq app: a package installed from a NuGet feed, which app instances run.
    /// </summary>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1", Kind = "App")]
    [StorageVersion]
    [KubernetesEntityShortNames("seqapp")]
    public partial class V1App :
        CustomKubernetesEntity<V1AppSpec, V1AppStatus>,
        V1InstanceEntity<V1AppSpec, V1AppStatus, V1AppConf, V1AppInfo>
    {

    }

}
