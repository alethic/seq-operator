using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Signals;

using k8s.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the decisions the base controllers make around a reconcile: whether a resource's object in Seq may be
    /// used through the Instance it now references, and when a reconcile is worth an event.
    /// </summary>
    [TestClass]
    public class EntityReconcileTests
    {

        static V1Instance Remote(string endpoint) => new V1Instance() { Metadata = new V1ObjectMeta() { Name = "seq", NamespaceProperty = "ops" }, Spec = new V1InstanceSpec() { Remote = new V1InstanceRemoteSpec() { Endpoint = endpoint } } };

        static V1Instance Deployed(string ns, string name) => new V1Instance() { Metadata = new V1ObjectMeta() { Name = name, NamespaceProperty = ns }, Spec = new V1InstanceSpec() };

        /// <summary>
        /// A deployed Instance is identified by its namespace and name, so one deleted and created again, which keeps its
        /// data volume, still reaches the same server; a remote one by its endpoint, whatever Instance points there.
        /// </summary>
        [TestMethod]
        public void ServerIdentifiesWhatTheInstanceReaches()
        {
            Assert.AreEqual("deployed ops/seq", V1SignalController.ServerOf(Deployed("ops", "seq")));
            Assert.AreEqual("remote https://seq.example.com", V1SignalController.ServerOf(Remote("https://seq.example.com/")));
            Assert.AreEqual(V1SignalController.ServerOf(Remote("https://Seq.Example.com")), V1SignalController.ServerOf(Remote(" https://seq.example.com/ ")));
            Assert.AreNotEqual(V1SignalController.ServerOf(Deployed("ops", "seq")), V1SignalController.ServerOf(Remote("http://seq.ops.svc.cluster.local/")));
            Assert.AreNotEqual(V1SignalController.ServerOf(Deployed("ops", "seq")), V1SignalController.ServerOf(Deployed("ops", "seq2")));
        }

        /// <summary>
        /// An object recorded on the server the Instance reaches may be used, as may one from before the server was
        /// recorded; once the Instance reaches another server, it may not.
        /// </summary>
        [TestMethod]
        public void OnlyTheRecordedServerIsAccepted()
        {
            Assert.IsTrue(V1SignalController.IsSameServer("deployed ops/seq", "deployed ops/seq"));
            Assert.IsTrue(V1SignalController.IsSameServer(null, "deployed ops/seq"));
            Assert.IsTrue(V1SignalController.IsSameServer("", "deployed ops/seq"));
            Assert.IsFalse(V1SignalController.IsSameServer("deployed ops/seq", "remote https://seq.example.com"));
        }

        /// <summary>
        /// A successful reconcile is worth an event only when the resource was not already ready.
        /// </summary>
        [TestMethod]
        public void BecomingReadyIsATransition()
        {
            Assert.IsTrue(V1SignalController.IsBecomingReady(null));
            Assert.IsTrue(V1SignalController.IsBecomingReady(new V1EntityCondition() { Type = "Ready", Status = "False" }));
            Assert.IsFalse(V1SignalController.IsBecomingReady(new V1EntityCondition() { Type = "Ready", Status = "True" }));
        }

        /// <summary>
        /// A failure is worth a Warning only when <c>Ready</c> does not already show the same one, so one that persists
        /// is not reported again on every retry.
        /// </summary>
        [TestMethod]
        public void OnlyNewFailuresAreReported()
        {
            Assert.IsTrue(V1SignalController.IsNewFailure(null, "down"));
            Assert.IsTrue(V1SignalController.IsNewFailure(new V1EntityCondition() { Type = "Ready", Status = "False" }, "down"));
            Assert.IsTrue(V1SignalController.IsNewFailure(new V1EntityCondition() { Type = "Ready", Status = "True" }, "down"));
            Assert.IsTrue(V1SignalController.IsNewFailure(new V1EntityCondition() { Type = "Ready", Status = "False", Error = "other" }, "down"));
            Assert.IsFalse(V1SignalController.IsNewFailure(new V1EntityCondition() { Type = "Ready", Status = "False", Error = "down" }, "down"));
        }

    }

}
