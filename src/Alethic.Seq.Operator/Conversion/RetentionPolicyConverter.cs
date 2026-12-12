using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;

using Alethic.Seq.Operator.RetentionPolicy;

using KubeOps.Operator.Web.Webhooks.Conversion;

namespace Alethic.Seq.Operator.Conversion
{

    /// <summary>
    /// Converts RetentionPolicies between v1, which is stored, and the frozen v1alpha1. v1alpha1 has no place for the
    /// <c>dataSource</c> and <c>removedSignalExpression</c> v1 added, so a RetentionPolicy written through v1alpha1
    /// loses them.
    /// </summary>
    [RequiresPreviewFeatures]
    [ConversionWebhook(typeof(V1RetentionPolicy))]
    public class RetentionPolicyConverter : ConversionWebhook<V1RetentionPolicy>
    {

        /// <inheritdoc />
        protected override IEnumerable<IEntityConverter<V1RetentionPolicy>> Converters => [new V1alpha1ToV1()];

        /// <summary>
        /// Converts between <see cref="V1alpha1RetentionPolicy"/> and <see cref="V1RetentionPolicy"/>.
        /// </summary>
        internal class V1alpha1ToV1 : IEntityConverter<V1alpha1RetentionPolicy, V1RetentionPolicy>
        {

            /// <inheritdoc />
            public V1RetentionPolicy Convert(V1alpha1RetentionPolicy from)
            {
                var result = new V1RetentionPolicy { Metadata = from.Metadata };
                result.Spec.InstanceRef = V1alpha1Mapping.ToV1(from.Spec?.InstanceRef);
                result.Spec.Conf = from.Spec?.Conf is { } conf ? new V1RetentionPolicyConf { RetentionTime = conf.RetentionTime } : null;
                result.Status.Id = from.Status?.Id;
                result.Status.Info = from.Status?.Info is { } info ? new V1RetentionPolicyInfo { RetentionTime = info.RetentionTime } : null;
                result.Status.Conditions = from.Status?.Conditions?.Select(i => V1alpha1Mapping.ToV1(i)).ToList() ?? [];
                return result;
            }

            /// <inheritdoc />
            public V1alpha1RetentionPolicy Revert(V1RetentionPolicy to)
            {
                var result = new V1alpha1RetentionPolicy { Metadata = to.Metadata };
                result.Spec.InstanceRef = V1alpha1Mapping.ToV1alpha1(to.Spec?.InstanceRef);
                result.Spec.Conf = to.Spec?.Conf is { } conf ? new V1alpha1RetentionPolicyConf { RetentionTime = conf.RetentionTime } : null;
                result.Status.Id = to.Status?.Id;
                result.Status.Info = to.Status?.Info is { } info ? new V1alpha1RetentionPolicyInfo { RetentionTime = info.RetentionTime } : null;
                result.Status.Conditions = to.Status?.Conditions?.Select(i => V1alpha1Mapping.ToV1alpha1(i)).ToList() ?? [];
                return result;
            }

        }

    }

}
