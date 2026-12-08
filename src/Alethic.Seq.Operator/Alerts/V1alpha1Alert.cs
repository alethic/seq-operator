using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.Alerts
{

    /// <summary>
    /// The deprecated <c>v1alpha1</c> version of <see cref="V1Alert"/>, with the schema it was released with. Exists only
    /// so the CustomResourceDefinition keeps serving <c>v1alpha1</c> to existing clients: the operator works with
    /// <see cref="V1Alert"/>, which is also the storage version.
    /// </summary>
    /// <remarks>
    /// v1 has grown since, so the API server converts between the two through the operator's conversion webhook,
    /// <see cref="Conversion.AlertConverter"/>. v1alpha1 has no place for what v1 added, so an object written through v1alpha1 loses
    /// it. Never change this type's schema: v1alpha1 stays as it was released.
    /// </remarks>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1alpha1", Kind = "Alert")]
    [KubernetesEntityShortNames("seqalert")]
    public partial class V1alpha1Alert : CustomKubernetesEntity<V1alpha1AlertSpec, V1alpha1AlertStatus>
    {

    }

}
