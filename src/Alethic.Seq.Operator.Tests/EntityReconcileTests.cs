using Alethic.Seq.Operator.Signals;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the decisions the base controllers make around a reconcile: whether a resource's object in Seq may be
    /// used with the Instance it now references, and when a reconcile is worth an event.
    /// </summary>
    [TestClass]
    public class EntityReconcileTests
    {

        /// <summary>
        /// An object recorded in the Instance the resource references may be used.
        /// </summary>
        [TestMethod]
        public void SameInstanceIsAccepted()
        {
            Assert.IsNull(V1SignalController.CheckInstanceUid("uid-a", "uid-a"));
        }

        /// <summary>
        /// A resource from before the Instance was recorded is taken to be in the Instance it references.
        /// </summary>
        [TestMethod]
        public void UnrecordedInstanceIsAccepted()
        {
            Assert.IsNull(V1SignalController.CheckInstanceUid(null, "uid-a"));
            Assert.IsNull(V1SignalController.CheckInstanceUid("", "uid-a"));
        }

        /// <summary>
        /// Once <c>spec.instanceRef</c> names another Instance, the ID is refused, and the user is told to recreate the
        /// resource.
        /// </summary>
        [TestMethod]
        public void OtherInstanceIsRefused()
        {
            var message = V1SignalController.CheckInstanceUid("uid-a", "uid-b");
            Assert.IsNotNull(message);
            StringAssert.Contains(message, "uid-a");
            StringAssert.Contains(message, "uid-b");
            StringAssert.Contains(message, "delete the resource and create it again");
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
