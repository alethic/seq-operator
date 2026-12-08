using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.AppInstances
{

    /// <summary>
    /// A configured instance of a Seq app, such as one that sends email to a team. Alerts send their notifications to
    /// app instances.
    /// </summary>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1", Kind = "AppInstance")]
    [StorageVersion]
    [KubernetesEntityShortNames("seqappinstance")]
    public partial class V1AppInstance :
        CustomKubernetesEntity<V1AppInstanceSpec, V1AppInstanceStatus>,
        V1InstanceEntity<V1AppInstanceSpec, V1AppInstanceStatus, V1AppInstanceConf, V1AppInstanceInfo>
    {

    }

}
