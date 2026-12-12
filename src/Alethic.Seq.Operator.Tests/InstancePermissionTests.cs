using Alethic.Seq.Operator.Instance;

using k8s.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the permissions an Instance grants when it does not set <c>spec.permissions</c>.
    /// </summary>
    [TestClass]
    public class InstancePermissionTests
    {

        /// <summary>
        /// An Instance in the <c>seq</c> namespace that does not set <c>spec.permissions</c>.
        /// </summary>
        static readonly V1Instance Instance = new()
        {
            Metadata = new V1ObjectMeta() { NamespaceProperty = "seq", Name = "seq" },
            Spec = new V1InstanceSpec(),
        };

        /// <summary>
        /// Builds a namespace with the given name.
        /// </summary>
        static V1Namespace Namespace(string name) => new() { Metadata = new V1ObjectMeta() { Name = name } };

        /// <summary>
        /// The Instance's own namespace may create every kind, and attach Signals.
        /// </summary>
        [TestMethod]
        public void DefaultsAllowEveryKindInTheSameNamespace()
        {
            var ns = Namespace("seq");
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.ApiKeys?.Create));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.Alerts?.Create));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.RetentionPolicies?.Create));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.Signals?.Create));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.Signals?.Attach));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.NuGetFeeds?.Create));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.Apps?.Create));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.AppInstances?.Create));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.Dashboards?.Create));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.SqlQueries?.Create));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.Workspaces?.Create));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.ExpressionIndexes?.Create));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.MetricsViews?.Create));
            Assert.IsTrue(Instance.CheckPermission(ns, false, p => p.Users?.Create));
        }

        /// <summary>
        /// Another namespace may create nothing.
        /// </summary>
        [TestMethod]
        public void DefaultsAllowNothingFromOtherNamespaces()
        {
            var ns = Namespace("app");
            Assert.IsFalse(Instance.CheckPermission(ns, false, p => p.ApiKeys?.Create));
            Assert.IsFalse(Instance.CheckPermission(ns, false, p => p.Signals?.Create));
            Assert.IsFalse(Instance.CheckPermission(ns, false, p => p.Apps?.Create));
            Assert.IsFalse(Instance.CheckPermission(ns, false, p => p.AppInstances?.Create));
            Assert.IsFalse(Instance.CheckPermission(ns, false, p => p.Dashboards?.Create));
            Assert.IsFalse(Instance.CheckPermission(ns, false, p => p.SqlQueries?.Create));
            Assert.IsFalse(Instance.CheckPermission(ns, false, p => p.Workspaces?.Create));
            Assert.IsFalse(Instance.CheckPermission(ns, false, p => p.ExpressionIndexes?.Create));
            Assert.IsFalse(Instance.CheckPermission(ns, false, p => p.MetricsViews?.Create));
            Assert.IsFalse(Instance.CheckPermission(ns, false, p => p.Users?.Create));
        }

    }

}
