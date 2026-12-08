using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.ApiKey
{

    /// <summary>
    /// A Seq API key: a token that identifies and authenticates a source of events or a client of the Seq API, with the
    /// permissions it is given. The Seq endpoint and the token are written to a secret.
    /// </summary>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1", Kind = "ApiKey")]
    [StorageVersion]
    [KubernetesEntityShortNames("seqapikey")]
    public partial class V1ApiKey :
        CustomKubernetesEntity<V1ApiKeySpec, V1ApiKeyStatus>,
        V1InstanceEntity<V1ApiKeySpec, V1ApiKeyStatus, V1ApiKeyConf, V1ApiKeyInfo>
    {
        
    }

}
