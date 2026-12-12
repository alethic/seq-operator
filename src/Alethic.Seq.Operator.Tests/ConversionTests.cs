using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Nodes;

using Alethic.Seq.Operator.Alerts;
using Alethic.Seq.Operator.Conversion;
using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.RetentionPolicy;
using Alethic.Seq.Operator.Shared;

using k8s;
using k8s.Models;

using KubeOps.Operator.Web.Webhooks.Conversion;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the conversion of Alerts, Instances and RetentionPolicies between v1 and the frozen v1alpha1, both field by
    /// field and through the conversion webhook.
    /// </summary>
    [TestClass]
    [RequiresPreviewFeatures]
    public class ConversionTests
    {

        /// <summary>
        /// Converts Alerts between v1alpha1 and v1.
        /// </summary>
        static readonly AlertConverter.V1alpha1ToV1 Alerts = new();
        /// <summary>
        /// Converts Instances between v1alpha1 and v1.
        /// </summary>
        static readonly InstanceConverter.V1alpha1ToV1 Instances = new();

        /// <summary>
        /// Builds a v1 Alert with its conf, status info and conditions set, including the fields v1alpha1 has no place
        /// for.
        /// </summary>
        static V1Alert Alert() => new()
        {
            Metadata = new V1ObjectMeta { Name = "errors", NamespaceProperty = "logging" },
            Spec = new V1AlertSpec
            {
                InstanceRef = new V1InstanceReference { Name = "seq" },
                Conf = new V1AlertConf
                {
                    Title = "Errors",
                    Description = "Too many",
                    Protected = true,
                    SignalExpression = new V1SignalExpression { SignalRef = new() { Id = "signal-1" } },
                },
            },
            Status = new V1AlertStatus
            {
                Id = "alert-1",
                LastAppliedHash = "abc",
                Info = new V1AlertInfo { Title = "Errors", Protected = true, Disabled = false, Having = "count > 0", SignalExpression = "signal-1" },
                Conditions = [new V1EntityCondition { Type = "Ready", Status = "True" }],
            },
        };

        /// <summary>
        /// Reverting a v1 Alert to v1alpha1 carries over its name, instance reference, conf, status ID, info and
        /// conditions.
        /// </summary>
        [TestMethod]
        public void AlertRevertSetsEveryV1alpha1Field()
        {
            var alert = Alerts.Revert(Alert());
            Assert.AreEqual("errors", alert.Metadata.Name);
            Assert.AreEqual("seq", alert.Spec.InstanceRef!.Name);
            Assert.AreEqual("Errors", alert.Spec.Conf!.Title);
            Assert.AreEqual("Too many", alert.Spec.Conf.Description);
            Assert.AreEqual("alert-1", alert.Status.Id);
            Assert.IsTrue(alert.Status.Info!.Protected);
            Assert.IsFalse(alert.Status.Info.Disabled);
            Assert.AreEqual("count > 0", alert.Status.Info.Having);
            Assert.AreEqual("Ready", alert.Status.Conditions[0].Type);
        }

        /// <summary>
        /// Converting a v1alpha1 Alert to v1 carries over its instance reference, conf, status ID and info.
        /// </summary>
        [TestMethod]
        public void AlertConvertSetsEveryV1alpha1Field()
        {
            var alert = Alerts.Convert(new V1alpha1Alert
            {
                Metadata = new V1ObjectMeta { Name = "errors" },
                Spec = new V1alpha1AlertSpec { InstanceRef = new V1alpha1InstanceReference { Name = "seq" }, Conf = new V1alpha1AlertConf { Title = "Errors", Description = "Too many" } },
                Status = new V1alpha1AlertStatus { Id = "alert-1", Info = new V1alpha1AlertInfo { Protected = true, Disabled = true, Having = "count > 0" } },
            });

            Assert.AreEqual("seq", alert.Spec.InstanceRef!.Name);
            Assert.AreEqual("Errors", alert.Spec.Conf!.Title);
            Assert.AreEqual("Too many", alert.Spec.Conf.Description);
            Assert.AreEqual("alert-1", alert.Status.Id);
            Assert.IsTrue(alert.Status.Info!.Protected);
            Assert.IsTrue(alert.Status.Info.Disabled);
            Assert.AreEqual("count > 0", alert.Status.Info.Having);
        }

        /// <summary>
        /// v1alpha1 has no place for what v1 added, so an Alert written back through v1alpha1 loses it.
        /// </summary>
        [TestMethod]
        public void AlertWrittenThroughV1alpha1LosesWhatOnlyV1Has()
        {
            var alert = Alerts.Convert(Alerts.Revert(Alert()));
            Assert.AreEqual("Errors", alert.Spec.Conf!.Title);
            Assert.IsNull(alert.Spec.Conf.Protected);
            Assert.IsNull(alert.Spec.Conf.SignalExpression);
            Assert.IsNull(alert.Status.LastAppliedHash);
            Assert.IsNull(alert.Status.Info!.SignalExpression);
        }

        /// <summary>
        /// A v1alpha1 Alert with neither a conf nor a status converts to a v1 Alert with no conf and no status info.
        /// </summary>
        [TestMethod]
        public void AlertWithoutConfOrStatusConverts()
        {
            var alert = Alerts.Convert(new V1alpha1Alert { Metadata = new V1ObjectMeta { Name = "errors" }, Spec = new V1alpha1AlertSpec() });
            Assert.IsNull(alert.Spec.Conf);
            Assert.IsNull(alert.Status.Info);
        }

        /// <summary>
        /// Builds a v1 Instance with a remote endpoint, a Ready condition and two permission entries that grant kinds
        /// v1alpha1 knows alongside kinds only v1 has.
        /// </summary>
        static V1Instance Instance() => new()
        {
            Metadata = new V1ObjectMeta { Name = "seq", NamespaceProperty = "logging" },
            Spec = new V1InstanceSpec
            {
                Remote = new V1InstanceRemoteSpec { Endpoint = "http://seq" },
                Permissions =
                [
                    new V1InstancePermission { Namespaces = new() { From = V1InstancePermissionNamespaceFrom.Same }, Alerts = new() { Create = true }, Apps = new() { Create = true }, Dashboards = new() { Create = true }, SqlQueries = new() { Create = true }, Users = new() { Create = true } },
                    new V1InstancePermission { Namespaces = new() { From = V1InstancePermissionNamespaceFrom.All }, Signals = new() { Attach = true }, AppInstances = new() { Create = true }, Workspaces = new() { Create = true }, ExpressionIndexes = new() { Create = true }, MetricsViews = new() { Create = true } },
                ],
            },
            Status = new V1InstanceStatus { Conditions = [new V1EntityCondition { Type = "Ready", Status = "True" }] },
        };

        /// <summary>
        /// Reverting a v1 Instance to v1alpha1 carries over its remote endpoint, every permission entry with its
        /// namespaces and the kinds v1alpha1 knows, and its conditions.
        /// </summary>
        [TestMethod]
        public void InstanceRevertSetsEveryV1alpha1Field()
        {
            var instance = Instances.Revert(Instance());
            Assert.AreEqual("http://seq", instance.Spec.Remote!.Endpoint);
            Assert.AreEqual(2, instance.Spec.Permissions!.Length);
            Assert.AreEqual(V1alpha1InstancePermissionNamespaceFrom.Same, instance.Spec.Permissions[0].Namespaces!.From);
            Assert.IsTrue(instance.Spec.Permissions[0].Alerts!.Create);
            Assert.IsTrue(instance.Spec.Permissions[1].Signals!.Attach);
            Assert.AreEqual("Ready", instance.Status.Conditions[0].Type);
        }

        /// <summary>
        /// v1alpha1 permissions have no place for nuGetFeeds, apps, appInstances, dashboards, sqlQueries, workspaces,
        /// expressionIndexes, metricsViews and users, so an Instance written back through v1alpha1 loses them.
        /// </summary>
        [TestMethod]
        public void InstanceWrittenThroughV1alpha1LosesTheNewPermissions()
        {
            var instance = Instances.Convert(Instances.Revert(Instance()));
            Assert.IsTrue(instance.Spec.Permissions![0].Alerts!.Create);
            Assert.IsNull(instance.Spec.Permissions[0].Apps);
            Assert.IsNull(instance.Spec.Permissions[1].AppInstances);
            Assert.IsNull(instance.Spec.Permissions[0].Dashboards);
            Assert.IsNull(instance.Spec.Permissions[0].SqlQueries);
            Assert.IsNull(instance.Spec.Permissions[0].Users);
            Assert.IsNull(instance.Spec.Permissions[1].Workspaces);
            Assert.IsNull(instance.Spec.Permissions[1].ExpressionIndexes);
            Assert.IsNull(instance.Spec.Permissions[1].MetricsViews);
        }

        /// <summary>
        /// Sends a ConversionReview through the webhook as the API server would, and checks each converted object comes
        /// back as the version asked for.
        /// </summary>
        /// <param name="from">The API version the Alert is sent in.</param>
        /// <param name="desired">The API version the review asks for.</param>
        [TestMethod]
        [DataRow("seq.k8s.datalust.co/v1", "seq.k8s.datalust.co/v1alpha1")]
        [DataRow("seq.k8s.datalust.co/v1alpha1", "seq.k8s.datalust.co/v1")]
        public void WebhookReturnsTheDesiredVersion(string from, string desired)
        {
            var source = from.EndsWith("/v1") ? KubernetesJson.Serialize(Alert()) : KubernetesJson.Serialize(Alerts.Revert(Alert()));
            var review = new JsonObject
            {
                ["apiVersion"] = "apiextensions.k8s.io/v1",
                ["kind"] = "ConversionReview",
                ["request"] = new JsonObject
                {
                    ["uid"] = "request-1",
                    ["desiredAPIVersion"] = desired,
                    ["objects"] = new JsonArray(JsonNode.Parse(source)),
                },
            };

            var request = JsonSerializer.Deserialize<ConversionRequest>(review.ToJsonString(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            var result = new AlertConverter().Convert(request);

            var response = JsonNode.Parse(JsonSerializer.Serialize(result, result.GetType(), new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;
            var converted = response["response"]!["convertedObjects"]![0]!;
            Assert.AreEqual(desired, converted["apiVersion"]!.GetValue<string>(), response.ToJsonString());
            Assert.AreEqual("Alert", converted["kind"]!.GetValue<string>());
            Assert.AreEqual("Errors", converted["spec"]!["conf"]!["title"]!.GetValue<string>());
        }

        /// <summary>
        /// Converts RetentionPolicies between v1alpha1 and v1.
        /// </summary>
        static readonly RetentionPolicyConverter.V1alpha1ToV1 RetentionPolicies = new();

        /// <summary>
        /// A v1 RetentionPolicy goes to v1alpha1 with its retention time, and comes back without the data source and
        /// signal expression v1alpha1 has no place for.
        /// </summary>
        [TestMethod]
        public void RetentionPolicyWrittenThroughV1alpha1LosesWhatOnlyV1Has()
        {
            var policy = new V1RetentionPolicy
            {
                Metadata = new V1ObjectMeta { Name = "debug", NamespaceProperty = "logging" },
                Spec = new V1RetentionPolicySpec
                {
                    InstanceRef = new V1InstanceReference { Name = "seq" },
                    Conf = new V1RetentionPolicyConf { RetentionTime = "1.00:00:00", DataSource = V1DataSource.Stream, RemovedSignalExpression = new() { SignalRef = new() { Name = "debug" } } },
                },
                Status = new V1RetentionPolicyStatus { Id = "retentionpolicy-1", Info = new V1RetentionPolicyInfo { RetentionTime = "1.00:00:00", DataSource = V1DataSource.Stream, RemovedSignalExpression = "signal-1" } },
            };

            var reverted = RetentionPolicies.Revert(policy);
            Assert.AreEqual("1.00:00:00", reverted.Spec.Conf!.RetentionTime);
            Assert.AreEqual("seq", reverted.Spec.InstanceRef!.Name);
            Assert.AreEqual("retentionpolicy-1", reverted.Status.Id);

            var converted = RetentionPolicies.Convert(reverted);
            Assert.AreEqual("1.00:00:00", converted.Spec.Conf!.RetentionTime);
            Assert.IsNull(converted.Spec.Conf.DataSource);
            Assert.IsNull(converted.Spec.Conf.RemovedSignalExpression);
            Assert.IsNull(converted.Status.Info!.RemovedSignalExpression);
        }

    }

}
