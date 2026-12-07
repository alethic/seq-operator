using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;

using Alethic.Seq.Operator.Instance;

using KubeOps.Operator.Web.Webhooks.Conversion;

namespace Alethic.Seq.Operator.Conversion
{

    /// <summary>
    /// Converts Instances between v1, which is stored, and the frozen v1alpha1. v1alpha1 permissions have no place for
    /// <c>nuGetFeeds</c>, <c>apps</c> and <c>appInstances</c>, so an Instance written through v1alpha1 loses them.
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
                result.Spec.Remote = from.Spec?.Remote;
                result.Spec.Deployment = from.Spec?.Deployment;
                result.Spec.Permissions = from.Spec?.Permissions?.Select(i => new InstancePermission
                {
                    Namespaces = i.Namespaces,
                    Alerts = i.Alerts,
                    ApiKeys = i.ApiKeys,
                    RetentionPolicies = i.RetentionPolicies,
                    Signals = i.Signals,
                }).ToArray();
                result.Spec.Conf = from.Spec?.Conf;
                result.Status = from.Status;
                return result;
            }

            /// <inheritdoc />
            public V1alpha1Instance Revert(V1Instance to)
            {
                var result = new V1alpha1Instance { Metadata = to.Metadata };
                result.Spec.Remote = to.Spec?.Remote;
                result.Spec.Deployment = to.Spec?.Deployment;
                result.Spec.Permissions = to.Spec?.Permissions?.Select(i => new V1alpha1InstancePermission
                {
                    Namespaces = i.Namespaces,
                    Alerts = i.Alerts,
                    ApiKeys = i.ApiKeys,
                    RetentionPolicies = i.RetentionPolicies,
                    Signals = i.Signals,
                }).ToArray();
                result.Spec.Conf = to.Spec?.Conf;
                result.Status = to.Status;
                return result;
            }

        }

    }

}
