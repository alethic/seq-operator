using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;

using Alethic.Seq.Operator.Alerts;
using Alethic.Seq.Operator.Shared;

using KubeOps.Operator.Web.Webhooks.Conversion;

namespace Alethic.Seq.Operator.Conversion
{

    /// <summary>
    /// Converts Alerts between v1, which is stored, and the frozen v1alpha1. v1alpha1 has no place for what v1 added,
    /// so an Alert written through v1alpha1 loses it.
    /// </summary>
    [RequiresPreviewFeatures]
    [ConversionWebhook(typeof(V1Alert))]
    public class AlertConverter : ConversionWebhook<V1Alert>
    {

        /// <inheritdoc />
        protected override IEnumerable<IEntityConverter<V1Alert>> Converters => [new V1alpha1ToV1()];

        /// <summary>
        /// Converts between <see cref="V1alpha1Alert"/> and <see cref="V1Alert"/>.
        /// </summary>
        internal class V1alpha1ToV1 : IEntityConverter<V1alpha1Alert, V1Alert>
        {

            /// <inheritdoc />
            public V1Alert Convert(V1alpha1Alert from)
            {
                var result = new V1Alert { Metadata = from.Metadata };
                result.Spec.InstanceRef = V1alpha1Mapping.ToV1(from.Spec?.InstanceRef);
                result.Spec.Conf = from.Spec?.Conf is { } conf ? new V1AlertConf { Title = conf.Title, Description = conf.Description } : null;
                result.Status.Id = from.Status?.Id;
                result.Status.Info = from.Status?.Info is { } info ? new V1AlertInfo
                {
                    Title = info.Title,
                    Description = info.Description,
                    OwnerId = info.OwnerId,
                    Protected = info.Protected,
                    Disabled = info.Disabled,
                    Where = info.Where,
                    GroupBy = info.GroupBy?.Select(i => V1alpha1Mapping.ToV1(i)).ToList(),
                    TimeGrouping = V1alpha1Mapping.DurationToV1(info.TimeGrouping),
                    Select = info.Select?.Select(i => V1alpha1Mapping.ToV1(i)).ToList(),
                    Having = info.Having,
                    NotificationLevel = V1alpha1Mapping.ToV1(info.NotificationLevel),
                    NotificationProperties = info.NotificationProperties?.ToDictionary(i => i.Key, i => EventPropertyValues.FromText(i.Value)),
                    SuppressionTime = V1alpha1Mapping.DurationToV1(info.SuppressionTime),
                } : null;
                result.Status.Conditions = from.Status?.Conditions?.Select(i => V1alpha1Mapping.ToV1(i)).ToList() ?? [];
                return result;
            }

            /// <inheritdoc />
            public V1alpha1Alert Revert(V1Alert to)
            {
                var result = new V1alpha1Alert { Metadata = to.Metadata };
                result.Spec.InstanceRef = V1alpha1Mapping.ToV1alpha1(to.Spec?.InstanceRef);
                result.Spec.Conf = to.Spec?.Conf is { } conf ? new V1alpha1AlertConf { Title = conf.Title, Description = conf.Description } : null;
                result.Status.Id = to.Status?.Id;
                result.Status.Info = to.Status?.Info is { } info ? new V1alpha1AlertInfo
                {
                    Title = info.Title,
                    Description = info.Description,
                    OwnerId = info.OwnerId,
                    Protected = info.Protected,
                    Disabled = info.Disabled,
                    Where = info.Where,
                    GroupBy = info.GroupBy?.Select(i => V1alpha1Mapping.ToV1alpha1(i)).ToList(),
                    TimeGrouping = V1alpha1Mapping.DurationToV1alpha1(info.TimeGrouping),
                    Select = info.Select?.Select(i => V1alpha1Mapping.ToV1alpha1(i)).ToList(),
                    Having = info.Having,
                    NotificationLevel = V1alpha1Mapping.ToV1alpha1(info.NotificationLevel),
                    NotificationProperties = info.NotificationProperties?.ToDictionary(i => i.Key, i => EventPropertyValues.ToText(i.Value)),
                    SuppressionTime = V1alpha1Mapping.DurationToV1alpha1(info.SuppressionTime),
                } : null;
                result.Status.Conditions = to.Status?.Conditions?.Select(i => V1alpha1Mapping.ToV1alpha1(i)).ToList() ?? [];
                return result;
            }

        }

    }

}
