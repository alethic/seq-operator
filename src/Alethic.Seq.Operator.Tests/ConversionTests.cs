using System.Collections.Generic;
using System.Runtime.Versioning;

using Alethic.Seq.Operator.Alerts;
using Alethic.Seq.Operator.Conversion;
using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Shared;

using k8s;
using k8s.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    [TestClass]
    [RequiresPreviewFeatures]
    public class ConversionTests
    {

        static readonly AlertConverter.V1alpha1ToV1 Alerts = new();
        static readonly InstanceConverter.V1alpha1ToV1 Instances = new();

        static string Json(object? value) => KubernetesJson.Serialize(value);

        static V1Alert PlainAlert() => new()
        {
            Metadata = new V1ObjectMeta { Name = "errors", NamespaceProperty = "logging", Annotations = new Dictionary<string, string> { ["team"] = "payments" } },
            Spec = new V1AlertSpec { InstanceRef = new V1InstanceReference { Name = "seq" }, Conf = new AlertConf { Title = "Errors", Description = "Too many" } },
            Status = new V1AlertStatus
            {
                Id = "alert-1",
                Info = new AlertInfo { Title = "Errors", IsProtected = true, IsDisabled = false, Having = "count > 0", TimeGrouping = "00:01:00" },
                Conditions = [new V1EntityCondition { Type = "Ready", Status = "True" }],
            },
        };

        static V1Alert FullAlert()
        {
            var alert = PlainAlert();
            alert.Spec.Conf!.IsProtected = true;
            alert.Spec.Conf.SignalExpression = new SignalExpression { Union = [new() { Id = "signal-1" }, new() { SignalRef = new() { Name = "orders" } }] };
            alert.Spec.Conf.NotificationChannels = [new() { AppInstanceRef = new() { Name = "ops-email" }, AppSettingOverrides = [new() { Name = "To", Value = "ops@example.com" }] }];
            alert.Status.LastAppliedHash = "abc";
            alert.Status.Info!.SignalExpression = "signal-1~signal-2";
            return alert;
        }

        [TestMethod]
        public void AlertV1alpha1CanHoldIsLeftUnannotated()
        {
            var down = Alerts.Revert(PlainAlert());
            Assert.AreEqual("Errors", down.Spec.Conf!.Title);
            Assert.IsTrue(down.Status.Info!.Protected);
            Assert.IsFalse(down.Metadata.Annotations.ContainsKey(V1alpha1Conversion.PreservedAnnotation));
            Assert.AreEqual("payments", down.Metadata.Annotations["team"]);

            var up = Alerts.Convert(down);
            Assert.AreEqual(Json(PlainAlert().Spec), Json(up.Spec));
            Assert.AreEqual(Json(PlainAlert().Status), Json(up.Status));
        }

        [TestMethod]
        public void AlertRoundTripsThroughV1alpha1WithoutLoss()
        {
            var down = Alerts.Revert(FullAlert());
            Assert.IsTrue(down.Metadata.Annotations.ContainsKey(V1alpha1Conversion.PreservedAnnotation));

            // v1alpha1 has no place for these, so the frozen schema would otherwise drop them
            var up = Alerts.Convert(KubernetesJson.Deserialize<V1alpha1Alert>(KubernetesJson.Serialize(down)));
            Assert.AreEqual(Json(FullAlert().Spec), Json(up.Spec));
            Assert.AreEqual(Json(FullAlert().Status), Json(up.Status));
            Assert.IsFalse(up.Metadata.Annotations.ContainsKey(V1alpha1Conversion.PreservedAnnotation));
            Assert.AreEqual("payments", up.Metadata.Annotations["team"]);
        }

        [TestMethod]
        public void AlertV1alpha1ChangesWinOverWhatWasPreserved()
        {
            var down = Alerts.Revert(FullAlert());
            down.Spec.Conf!.Title = "Fatal errors";
            down.Spec.Conf.Description = null;

            var up = Alerts.Convert(down);
            Assert.AreEqual("Fatal errors", up.Spec.Conf!.Title);
            Assert.IsNull(up.Spec.Conf.Description);
            Assert.IsTrue(up.Spec.Conf.IsProtected);
            Assert.AreEqual("ops-email", up.Spec.Conf.NotificationChannels![0].AppInstanceRef!.Name);
        }

        [TestMethod]
        public void AlertWithoutARecordConvertsFromV1alpha1Alone()
        {
            var old = new V1alpha1Alert
            {
                Metadata = new V1ObjectMeta { Name = "errors" },
                Spec = new V1alpha1AlertSpec { InstanceRef = new V1InstanceReference { Name = "seq" }, Conf = new V1alpha1AlertConf { Title = "Errors" } },
                Status = new V1alpha1AlertStatus { Id = "alert-1", Info = new V1alpha1AlertInfo { Protected = true, Disabled = true } },
            };

            var up = Alerts.Convert(old);
            Assert.AreEqual("Errors", up.Spec.Conf!.Title);
            Assert.IsNull(up.Spec.Conf.SignalExpression);
            Assert.AreEqual("alert-1", up.Status.Id);
            Assert.IsTrue(up.Status.Info!.IsProtected);
            Assert.IsTrue(up.Status.Info.IsDisabled);
        }

        [TestMethod]
        public void UnreadableRecordIsIgnored()
        {
            var down = Alerts.Revert(FullAlert());
            down.Metadata.Annotations[V1alpha1Conversion.PreservedAnnotation] = "{not json";

            var up = Alerts.Convert(down);
            Assert.AreEqual("Errors", up.Spec.Conf!.Title);
            Assert.IsNull(up.Spec.Conf.SignalExpression);
            Assert.IsFalse(up.Metadata.Annotations.ContainsKey(V1alpha1Conversion.PreservedAnnotation));
        }

        [TestMethod]
        public void ConvertedObjectsCarryTheirOwnVersion()
        {
            var down = Alerts.Revert(FullAlert());
            Assert.AreEqual("seq.k8s.datalust.co/v1alpha1", down.ApiVersion);
            Assert.AreEqual("Alert", down.Kind);

            var up = Alerts.Convert(down);
            Assert.AreEqual("seq.k8s.datalust.co/v1", up.ApiVersion);
            Assert.AreEqual("Alert", up.Kind);
        }

        static V1Instance Instance() => new()
        {
            Metadata = new V1ObjectMeta { Name = "seq", NamespaceProperty = "logging" },
            Spec = new V1InstanceSpec
            {
                Remote = new InstanceRemoteSpec { Endpoint = "http://seq" },
                Permissions =
                [
                    new InstancePermission { Namespaces = new() { From = InstancePermissionNamespaceFrom.Same }, Alerts = new() { Create = true }, Apps = new() { Create = true }, NuGetFeeds = new() { Create = true } },
                    new InstancePermission { Namespaces = new() { From = InstancePermissionNamespaceFrom.All }, AppInstances = new() { Attach = true } },
                ],
            },
        };

        [TestMethod]
        public void InstancePermissionsRoundTripThroughV1alpha1()
        {
            var down = Instances.Revert(Instance());
            Assert.AreEqual(2, down.Spec.Permissions!.Length);
            Assert.IsTrue(down.Spec.Permissions[0].Alerts!.Create);
            Assert.IsTrue(down.Metadata.Annotations.ContainsKey(V1alpha1Conversion.PreservedAnnotation));

            var up = Instances.Convert(KubernetesJson.Deserialize<V1alpha1Instance>(KubernetesJson.Serialize(down)));
            Assert.AreEqual(Json(Instance().Spec), Json(up.Spec));
        }

        [TestMethod]
        public void InstancePermissionsAddedThroughV1alpha1HaveNoneOfTheNewKinds()
        {
            var down = Instances.Revert(Instance());
            down.Spec.Permissions = [down.Spec.Permissions![0], down.Spec.Permissions[1], new V1alpha1InstancePermission { Signals = new() { Create = true } }];

            var up = Instances.Convert(down);
            Assert.AreEqual(3, up.Spec.Permissions!.Length);
            Assert.IsTrue(up.Spec.Permissions[0].Apps!.Create);
            Assert.IsTrue(up.Spec.Permissions[1].AppInstances!.Attach);
            Assert.IsNull(up.Spec.Permissions[2].Apps);
            Assert.IsTrue(up.Spec.Permissions[2].Signals!.Create);
        }

        [TestMethod]
        public void InstanceWithoutNewPermissionsIsLeftUnannotated()
        {
            var instance = Instance();
            instance.Spec.Permissions = null;
            Assert.IsNull(Instances.Revert(instance).Metadata.Annotations);
        }

    }

}
