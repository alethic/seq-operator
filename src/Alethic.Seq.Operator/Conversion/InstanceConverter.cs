using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;

using Alethic.Seq.Operator.Instance;

using KubeOps.Operator.Web.Webhooks.Conversion;

namespace Alethic.Seq.Operator.Conversion
{

    /// <summary>
    /// Converts Instances between v1, which is stored, and the frozen v1alpha1. v1alpha1 permissions have no place for
    /// <c>nuGetFeeds</c>, <c>apps</c>, <c>appInstances</c> and <c>dashboards</c>, so an Instance written through v1alpha1
    /// loses them.
    /// </summary>
    [RequiresPreviewFeatures]
    [ConversionWebhook(typeof(V1Instance))]
    public class InstanceConverter : ConversionWebhook<V1Instance>
    {

        /// <inheritdoc />
        protected override IEnumerable<IEntityConverter<V1Instance>> Converters => [new V1alpha1ToV1()];

        /// <summary>
        /// Converts between <see cref="V1alpha1Instance"/> and <see cref="V1Instance"/>.
        /// </summary>
        internal class V1alpha1ToV1 : IEntityConverter<V1alpha1Instance, V1Instance>
        {

            /// <inheritdoc />
            public V1Instance Convert(V1alpha1Instance from)
            {
                var result = new V1Instance { Metadata = from.Metadata };
                result.Spec.Remote = V1alpha1Mapping.ToV1(from.Spec?.Remote);
                result.Spec.Deployment = V1alpha1Mapping.ToV1(from.Spec?.Deployment);
                result.Spec.Permissions = from.Spec?.Permissions?.Select(i => new V1InstancePermission
                {
                    Namespaces = V1alpha1Mapping.ToV1(i.Namespaces),
                    Alerts = V1alpha1Mapping.ToV1(i.Alerts),
                    ApiKeys = V1alpha1Mapping.ToV1(i.ApiKeys),
                    RetentionPolicies = V1alpha1Mapping.ToV1(i.RetentionPolicies),
                    Signals = V1alpha1Mapping.ToV1(i.Signals),
                }).ToArray();
                result.Spec.Conf = V1alpha1Mapping.ToV1(from.Spec?.Conf);
                result.Status = V1alpha1Mapping.ToV1(from.Status) ?? new();
                return result;
            }

            /// <inheritdoc />
            public V1alpha1Instance Revert(V1Instance to)
            {
                var result = new V1alpha1Instance { Metadata = to.Metadata };
                result.Spec.Remote = V1alpha1Mapping.ToV1alpha1(to.Spec?.Remote);
                result.Spec.Deployment = V1alpha1Mapping.ToV1alpha1(to.Spec?.Deployment);
                result.Spec.Permissions = to.Spec?.Permissions?.Select(i => new V1alpha1InstancePermission
                {
                    Namespaces = V1alpha1Mapping.ToV1alpha1(i.Namespaces),
                    Alerts = V1alpha1Mapping.ToV1alpha1(i.Alerts),
                    ApiKeys = V1alpha1Mapping.ToV1alpha1(i.ApiKeys),
                    RetentionPolicies = V1alpha1Mapping.ToV1alpha1(i.RetentionPolicies),
                    Signals = V1alpha1Mapping.ToV1alpha1(i.Signals),
                }).ToArray();
                result.Spec.Conf = V1alpha1Mapping.ToV1alpha1(to.Spec?.Conf);
                result.Status = V1alpha1Mapping.ToV1alpha1(to.Status) ?? new();
                return result;
            }

        }

    }

}
