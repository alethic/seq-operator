using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.SqlQueries
{

    /// <summary>
    /// A saved SQL query in a Seq instance, shared with every user, managed by the operator.
    /// </summary>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1", Kind = "SqlQuery", PluralName = "sqlqueries")]
    [StorageVersion]
    [KubernetesEntityShortNames("seqsqlquery")]
    public partial class V1SqlQuery :
        CustomKubernetesEntity<V1SqlQuerySpec, V1SqlQueryStatus>,
        V1InstanceEntity<V1SqlQuerySpec, V1SqlQueryStatus, V1SqlQueryConf, V1SqlQueryInfo>
    {

    }

}
