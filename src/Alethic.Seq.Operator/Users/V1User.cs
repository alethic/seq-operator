using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Users
{

    /// <summary>
    /// A user of a Seq instance, managed by the operator.
    /// </summary>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1", Kind = "User")]
    [StorageVersion]
    [KubernetesEntityShortNames("sequser")]
    public partial class V1User :
        CustomKubernetesEntity<V1UserSpec, V1UserStatus>,
        V1InstanceEntity<V1UserSpec, V1UserStatus, V1UserConf, V1UserInfo>
    {

    }

}
