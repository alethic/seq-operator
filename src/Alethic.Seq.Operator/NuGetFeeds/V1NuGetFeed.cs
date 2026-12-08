using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.NuGetFeeds
{

    /// <summary>
    /// A NuGet feed Seq installs app packages from.
    /// </summary>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1", Kind = "NuGetFeed")]
    [StorageVersion]
    [KubernetesEntityShortNames("seqnugetfeed")]
    public partial class V1NuGetFeed :
        CustomKubernetesEntity<V1NuGetFeedSpec, V1NuGetFeedStatus>,
        V1InstanceEntity<V1NuGetFeedSpec, V1NuGetFeedStatus, V1NuGetFeedConf, V1NuGetFeedInfo>
    {

    }

}
