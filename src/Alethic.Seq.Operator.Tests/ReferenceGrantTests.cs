using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.ReferenceGrants;
using Alethic.Seq.Operator.Signals;
using Alethic.Seq.Operator.Workspaces;

using k8s.Models;

using KubeOps.KubernetesClient;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers how ReferenceGrants are matched, and how a reference from one resource to another is resolved: freely
    /// within a namespace, and into another namespace only where a ReferenceGrant there allows it.
    /// </summary>
    [TestClass]
    public class ReferenceGrantTests
    {

        /// <summary>
        /// The Seq instance every resource here uses unless it says otherwise.
        /// </summary>
        static readonly V1Instance Instance = new() { Metadata = new V1ObjectMeta { Name = "seq", NamespaceProperty = "logging" } };

        /// <summary>
        /// The Workspace holding the references, in namespace <c>orders</c>.
        /// </summary>
        static readonly V1Workspace Workspace = new() { Metadata = new V1ObjectMeta { Name = "orders", NamespaceProperty = "orders" } };

        static V1Signal Signal(string ns, string name, string? id, string instanceName = "seq") => new()
        {
            Metadata = new V1ObjectMeta { Name = name, NamespaceProperty = ns },
            Spec = new V1SignalSpec { InstanceRef = new V1InstanceReference { Name = instanceName, Namespace = "logging" } },
            Status = new V1SignalStatus { Id = id },
        };

        static V1ReferenceGrant Grant(string ns, string fromNamespace, string? fromKind, string toKind, string? toName) => new()
        {
            Metadata = new V1ObjectMeta { Name = "grant", NamespaceProperty = ns },
            Spec = new V1ReferenceGrantSpec
            {
                From = [new V1ReferenceGrantFrom { Namespace = fromNamespace, Kind = fromKind }],
                To = [new V1ReferenceGrantTo { Kind = toKind, Name = toName }],
            },
        };

        /// <summary>
        /// A client answering from <paramref name="objects"/>, which records each resource read by name in
        /// <paramref name="reads"/>.
        /// </summary>
        static IKubernetesClient Kube(List<string> reads, params object[] objects) => FakeKubernetesClient.Create(
            (type, name, ns) =>
            {
                reads.Add($"{type.Name} {ns}/{name}");
                return objects.OfType<k8s.IKubernetesObject<V1ObjectMeta>>().FirstOrDefault(i => i.GetType() == type && i.Name() == name && i.Namespace() == ns);
            },
            (type, ns) => objects.OfType<k8s.IKubernetesObject<V1ObjectMeta>>().Where(i => i.GetType() == type && (ns is null || i.Namespace() == ns)));

        static Task<string> Resolve(IKubernetesClient kube, V1EntityReference reference) =>
            References.ResolveIdAsync<V1Signal>(kube, Instance, Workspace, "Workspace", "Signal", reference, i => i.Spec.InstanceRef, i => i.Status?.Id, CancellationToken.None);

        /// <summary>
        /// A grant matches on the referencing namespace, and on the kinds and name it gives; a kind or name left out
        /// matches any.
        /// </summary>
        [TestMethod]
        public void GrantsMatchWhatTheyName()
        {
            Assert.IsTrue(References.IsGranted([Grant("payments", "orders", "Workspace", "Signal", "payments")], "orders", "Workspace", "Signal", "payments"));
            Assert.IsTrue(References.IsGranted([Grant("payments", "orders", null, "Signal", null)], "orders", "Alert", "Signal", "anything"));

            Assert.IsFalse(References.IsGranted([Grant("payments", "orders", "Workspace", "Signal", "payments")], "shipping", "Workspace", "Signal", "payments"));
            Assert.IsFalse(References.IsGranted([Grant("payments", "orders", "Workspace", "Signal", "payments")], "orders", "Alert", "Signal", "payments"));
            Assert.IsFalse(References.IsGranted([Grant("payments", "orders", "Workspace", "Signal", "payments")], "orders", "Workspace", "SqlQuery", "payments"));
            Assert.IsFalse(References.IsGranted([Grant("payments", "orders", "Workspace", "Signal", "payments")], "orders", "Workspace", "Signal", "refunds"));
            Assert.IsFalse(References.IsGranted([], "orders", "Workspace", "Signal", "payments"));
            Assert.IsFalse(References.IsGranted([new V1ReferenceGrant { Spec = new V1ReferenceGrantSpec() }], "orders", "Workspace", "Signal", "payments"));
        }

        /// <summary>
        /// A resource in the same namespace is referenced by name without any grant.
        /// </summary>
        [TestMethod]
        public async Task SameNamespaceNeedsNoGrant()
        {
            var reads = new List<string>();
            Assert.AreEqual("signal-1", await Resolve(Kube(reads, Signal("orders", "orders", "signal-1")), new V1EntityReference { Name = "orders" }));
        }

        /// <summary>
        /// A name in another namespace without a grant there is refused before the resource is read, so the answer is
        /// the same whether or not it exists; with a grant, it resolves.
        /// </summary>
        [TestMethod]
        public async Task OtherNamespaceByNameNeedsAGrant()
        {
            var reads = new List<string>();
            var reference = new V1EntityReference { Name = "payments", Namespace = "payments" };

            var refused = await Assert.ThrowsExactlyAsync<RetryException>(() => Resolve(Kube(reads, Signal("payments", "payments", "signal-2")), reference));
            var missing = await Assert.ThrowsExactlyAsync<RetryException>(() => Resolve(Kube(reads), reference));
            Assert.AreEqual(refused.Message, missing.Message);
            StringAssert.Contains(refused.Message, "ReferenceGrant in payments");
            Assert.AreEqual(0, reads.Count);

            // a grant in the wrong namespace counts for nothing
            await Assert.ThrowsExactlyAsync<RetryException>(() => Resolve(Kube(reads, Signal("payments", "payments", "signal-2"), Grant("orders", "orders", null, "Signal", null)), reference));

            Assert.AreEqual("signal-2", await Resolve(Kube(reads, Signal("payments", "payments", "signal-2"), Grant("payments", "orders", "Workspace", "Signal", "payments")), reference));
        }

        /// <summary>
        /// An ID no resource manages, or one a resource of another Seq instance manages, needs no grant.
        /// </summary>
        [TestMethod]
        public async Task UnmanagedIdNeedsNoGrant()
        {
            var reads = new List<string>();
            Assert.AreEqual("signal-m33301", await Resolve(Kube(reads), new V1EntityReference { Id = "signal-m33301" }));
            Assert.AreEqual("signal-2", await Resolve(Kube(reads, Signal("payments", "payments", "signal-2", instanceName: "other")), new V1EntityReference { Id = "signal-2" }));
        }

        /// <summary>
        /// An ID managed by a resource in another namespace needs a grant there for that resource, unless a resource in
        /// the referencing namespace manages it too.
        /// </summary>
        [TestMethod]
        public async Task IdManagedElsewhereNeedsAGrant()
        {
            var reads = new List<string>();
            var reference = new V1EntityReference { Id = "signal-2" };

            var refused = await Assert.ThrowsExactlyAsync<RetryException>(() => Resolve(Kube(reads, Signal("payments", "payments", "signal-2")), reference));
            StringAssert.Contains(refused.Message, "managed in namespace payments");

            // a grant for another resource of the namespace does not cover it
            await Assert.ThrowsExactlyAsync<RetryException>(() => Resolve(Kube(reads, Signal("payments", "payments", "signal-2"), Grant("payments", "orders", null, "Signal", "refunds")), reference));

            Assert.AreEqual("signal-2", await Resolve(Kube(reads, Signal("payments", "payments", "signal-2"), Grant("payments", "orders", null, "Signal", "payments")), reference));
            Assert.AreEqual("signal-2", await Resolve(Kube(reads, Signal("payments", "payments", "signal-2"), Signal("orders", "adopted", "signal-2")), reference));
        }

    }

}
