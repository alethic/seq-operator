using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;

using Alethic.Seq.Operator.Instance;

using KubeOps.Operator.Web.Webhooks.Conversion;

namespace Alethic.Seq.Operator.Conversion
{

    /// <summary>
    /// Converts Instances between v1, which is stored, and the frozen v1alpha1.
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
            public V1Instance Convert(V1alpha1Instance from) => V1alpha1Conversion.Up<V1alpha1Instance, V1Instance, V1InstanceSpec, V1InstanceStatus>(from, Overlay);

            /// <inheritdoc />
            public V1alpha1Instance Revert(V1Instance to) => V1alpha1Conversion.Down<V1Instance, V1InstanceSpec, V1InstanceStatus, V1alpha1Instance>(to, Down, Overlay);

            static V1alpha1Instance Down(V1Instance source) => new V1alpha1Instance
            {
                Spec = new V1alpha1InstanceSpec
                {
                    Remote = source.Spec.Remote,
                    Deployment = source.Spec.Deployment,
                    Permissions = source.Spec.Permissions?.Select(i => new V1alpha1InstancePermission
                    {
                        Namespaces = i.Namespaces,
                        Alerts = i.Alerts,
                        ApiKeys = i.ApiKeys,
                        RetentionPolicies = i.RetentionPolicies,
                        Signals = i.Signals,
                    }).ToArray(),
                    Conf = source.Spec.Conf,
                },
                Status = source.Status,
            };

            /// <summary>
            /// Lays every field v1alpha1 has over <paramref name="target"/>, leaving the fields only v1 has as they are.
            /// The permissions v1alpha1 has no place for are kept by position, as they are matched in order.
            /// </summary>
            static void Overlay(V1alpha1Instance source, V1Instance target)
            {
                target.Spec ??= new V1InstanceSpec();
                target.Spec.Remote = source.Spec?.Remote;
                target.Spec.Deployment = source.Spec?.Deployment;
                target.Spec.Conf = source.Spec?.Conf;

                var preserved = target.Spec.Permissions;
                target.Spec.Permissions = source.Spec?.Permissions?.Select((i, n) => new InstancePermission
                {
                    Namespaces = i.Namespaces,
                    Alerts = i.Alerts,
                    ApiKeys = i.ApiKeys,
                    RetentionPolicies = i.RetentionPolicies,
                    Signals = i.Signals,
                    AppInstances = preserved?.ElementAtOrDefault(n)?.AppInstances,
                    Apps = preserved?.ElementAtOrDefault(n)?.Apps,
                    NuGetFeeds = preserved?.ElementAtOrDefault(n)?.NuGetFeeds,
                }).ToArray();

                // the status has the same schema in both versions
                if (source.Status is { } status)
                    target.Status = status;
            }

        }

    }

}
