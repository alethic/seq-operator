using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.ReferenceGrants
{

    /// <summary>
    /// Lets resources in other namespaces reference resources in this one. A resource may always reference one in its
    /// own namespace; a reference to one in another namespace, by name or by the ID of the object in Seq that it
    /// manages, needs a ReferenceGrant in the namespace being referenced. The operator only reads ReferenceGrants: they
    /// have no object in Seq.
    /// </summary>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1", Kind = "ReferenceGrant")]
    [StorageVersion]
    [KubernetesEntityShortNames("seqreferencegrant")]
    public partial class V1ReferenceGrant : CustomKubernetesEntity<V1ReferenceGrantSpec>
    {

    }

}
