using System.Collections.Generic;
using System.Runtime.Versioning;

using Alethic.Seq.Operator.Alerts;

using KubeOps.Operator.Web.Webhooks.Conversion;

namespace Alethic.Seq.Operator.Conversion
{

    /// <summary>
    /// Converts Alerts between v1, which is stored, and the frozen v1alpha1.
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
            public V1Alert Convert(V1alpha1Alert from) => V1alpha1Conversion.Up<V1alpha1Alert, V1Alert, V1AlertSpec, V1AlertStatus>(from, Overlay);

            /// <inheritdoc />
            public V1alpha1Alert Revert(V1Alert to) => V1alpha1Conversion.Down<V1Alert, V1AlertSpec, V1AlertStatus, V1alpha1Alert>(to, Down, Overlay);

            static V1alpha1Alert Down(V1Alert source) => new V1alpha1Alert
            {
                Spec = new V1alpha1AlertSpec
                {
                    InstanceRef = source.Spec.InstanceRef,
                    Conf = source.Spec.Conf is { } conf ? new V1alpha1AlertConf { Title = conf.Title, Description = conf.Description } : null,
                },
                Status = source.Status is { } status ? new V1alpha1AlertStatus
                {
                    Id = status.Id,
                    Info = status.Info is { } info ? new V1alpha1AlertInfo
                    {
                        Title = info.Title,
                        Description = info.Description,
                        OwnerId = info.OwnerId,
                        Protected = info.IsProtected,
                        Disabled = info.IsDisabled,
                        Where = info.Where,
                        GroupBy = info.GroupBy,
                        TimeGrouping = info.TimeGrouping,
                        Select = info.Select,
                        Having = info.Having,
                        NotificationLevel = info.NotificationLevel,
                        NotificationProperties = info.NotificationProperties,
                        SuppressionTime = info.SuppressionTime,
                    } : null,
                    Conditions = status.Conditions,
                } : new V1alpha1AlertStatus(),
            };

            /// <summary>
            /// Lays every field v1alpha1 has over <paramref name="target"/>, leaving the fields only v1 has as they are.
            /// </summary>
            static void Overlay(V1alpha1Alert source, V1Alert target)
            {
                target.Spec ??= new V1AlertSpec();
                target.Spec.InstanceRef = source.Spec?.InstanceRef;

                if (source.Spec?.Conf is { } conf)
                {
                    target.Spec.Conf ??= new AlertConf();
                    target.Spec.Conf.Title = conf.Title;
                    target.Spec.Conf.Description = conf.Description;
                }
                else
                {
                    target.Spec.Conf = null;
                }

                if (source.Status is not { } status)
                    return;

                target.Status ??= new V1AlertStatus();
                target.Status.Id = status.Id;
                target.Status.Conditions = status.Conditions ?? [];

                if (status.Info is { } info)
                {
                    target.Status.Info ??= new AlertInfo();
                    target.Status.Info.Title = info.Title;
                    target.Status.Info.Description = info.Description;
                    target.Status.Info.OwnerId = info.OwnerId;
                    target.Status.Info.IsProtected = info.Protected;
                    target.Status.Info.IsDisabled = info.Disabled;
                    target.Status.Info.Where = info.Where;
                    target.Status.Info.GroupBy = info.GroupBy;
                    target.Status.Info.TimeGrouping = info.TimeGrouping;
                    target.Status.Info.Select = info.Select;
                    target.Status.Info.Having = info.Having;
                    target.Status.Info.NotificationLevel = info.NotificationLevel;
                    target.Status.Info.NotificationProperties = info.NotificationProperties;
                    target.Status.Info.SuppressionTime = info.SuppressionTime;
                }
                else
                {
                    target.Status.Info = null;
                }
            }

        }

    }

}
