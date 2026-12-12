using System;
using System.Threading;
using System.Threading.Tasks;

using k8s;
using k8s.Models;

using KubeOps.Abstractions.Entities;
using KubeOps.Abstractions.Entities.Attributes;

using Microsoft.Extensions.Logging;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// A Seq instance: one the operator deploys in the cluster, or, when <see cref="V1InstanceSpec.Remote"/> is set,
    /// a remote one it connects to. Other resources reference it to create or attach to objects in that Seq, as its
    /// permissions allow.
    /// </summary>
    [EntityScope(EntityScope.Namespaced)]
    [KubernetesEntity(Group = "seq.k8s.datalust.co", ApiVersion = "v1", Kind = "Instance")]
    [StorageVersion]
    [KubernetesEntityShortNames("seqinstance")]
    public partial class V1Instance :
        CustomKubernetesEntity<V1InstanceSpec, V1InstanceStatus>,
        V1Entity<V1InstanceSpec, V1InstanceStatus, V1InstanceConf, V1InstanceInfo>
    {

        /// <summary>
        /// Default permission set if none specified.
        /// </summary>
        readonly static V1InstancePermission DefaultPermissions = new V1InstancePermission()
        {
            Namespaces = new V1InstancePermissionNamespaces
            {
                From = V1InstancePermissionNamespaceFrom.Same,
            },
            Alerts = new V1InstanceAlertPermissions()
            {
                Attach = true,
                Create = true,
            },
            ApiKeys = new V1InstanceApiKeyPermissions()
            {
                Attach = true,
                Create = true,
                SetTitle = true,
                SetIngest = true,
                SetOrganization = true,
                SetProject = true,
                SetPublic = true,
                SetRead = true,
                SetSystem = true,
                SetWrite = true,
            },
            AppInstances = new V1InstanceAppInstancePermissions()
            {
                Create = true,
            },
            Apps = new V1InstanceAppPermissions()
            {
                Create = true,
            },
            Dashboards = new V1InstanceDashboardPermissions()
            {
                Create = true,
            },
            ExpressionIndexes = new V1InstanceExpressionIndexPermissions()
            {
                Create = true,
            },
            MetricsViews = new V1InstanceMetricsViewPermissions()
            {
                Create = true,
            },
            NuGetFeeds = new V1InstanceNuGetFeedPermissions()
            {
                Create = true,
            },
            RetentionPolicies = new V1InstanceRetentionPolicyPermissions()
            {
                Attach = true,
                Create = true,
            },
            Signals = new V1InstanceSignalPermissions()
            {
                Attach = true,
                Create = true,
            },
            SqlQueries = new V1InstanceSqlQueryPermissions()
            {
                Create = true,
            },
            Users = new V1InstanceUserPermissions()
            {
                Create = true,
            },
            Workspaces = new V1InstanceWorkspacePermissions()
            {
                Create = true,
            },
        };

        /// <summary>
        /// Evaluates whether the given ns matches the specified label selector.
        /// </summary>
        /// <param name="ns"></param>
        /// <param name="selector"></param>
        /// <returns></returns>
        bool EvalLabelSelector(V1Namespace ns, V1LabelSelector selector)
        {
            // evaluate labels
            if (selector.MatchLabels is { } matchLabels)
                foreach (var kvp in matchLabels)
                    if (ns.GetLabel(kvp.Key) is not string s || kvp.Value != s)
                        return false;

            // evaluate expressions
            if (selector.MatchExpressions is { } matchExpressions)
                foreach (var matchExpression in matchExpressions)
                    throw new NotSupportedException("MatchExpressions are not yet supported.");

            return true;
        }

        /// <summary>
        /// Evaluates the given <see cref="V1InstancePermission"/> against the specified namespace name.
        /// </summary>
        /// <param name="ns"></param>
        /// <param name="permission"></param>
        /// <returns></returns>
        bool MatchPermission(V1Namespace ns, V1InstancePermission permission)
        {
            switch (permission.Namespaces?.From ?? V1InstancePermissionNamespaceFrom.Same)
            {
                case V1InstancePermissionNamespaceFrom.All:
                    return true;
                case V1InstancePermissionNamespaceFrom.Same:
                    return ns.Name() == Metadata.Namespace();
                case V1InstancePermissionNamespaceFrom.Selector:
                    return permission.Namespaces?.Selector is { } selector && EvalLabelSelector(ns, selector);
                default:
                    return false;
            }
        }

        /// <summary>
        /// Gets the first <see cref="V1InstancePermission"/> that apply to the specified namespace.
        /// </summary>
        /// <param name="ns"></param>
        /// <returns></returns>
        V1InstancePermission? MatchPermissions(V1Namespace ns)
        {
            foreach (var p in Spec.Permissions ?? [DefaultPermissions])
                if (MatchPermission(ns, p))
                    return p;

            return null;
        }

        /// <summary>
        /// Checks the given permission boolean. 
        /// </summary>
        /// <param name="ns"></param>
        /// <param name="defaultValue"></param>
        /// <param name="func"></param>
        /// <returns></returns>
        public bool CheckPermission(V1Namespace ns, bool defaultValue, Func<V1InstancePermission, bool?> func)
        {
            return MatchPermissions(ns) is { } p ? func(p) ?? defaultValue : defaultValue;
        }

        /// <summary>
        /// Checks the given permission boolean.
        /// </summary>
        /// <param name="lookup"></param>
        /// <param name="entity"></param>
        /// <param name="defaultValue"></param>
        /// <param name="func"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException"></exception>
        public async Task<bool> CheckPermissionAsync(LookupService lookup, IKubernetesObject<V1ObjectMeta> entity, bool defaultValue, Func<V1InstancePermission, bool?> func, CancellationToken cancellationToken)
        {
            var ns = await lookup.ResolveNamespaceAsync(entity.Namespace(), cancellationToken);
            if (ns is null)
                throw new InvalidOperationException($"{entity.Namespace()}/{entity.Name()} is invalid: cannot retrieve namespace.");

            return CheckPermission(ns, defaultValue, func);
        }

    }

}
