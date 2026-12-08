using System;
using System.Collections.Generic;
using System.Linq;

using Alethic.Seq.Operator.ApiKey;
using Alethic.Seq.Operator.Instance;

using k8s.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers which Seq permissions an ApiKey may be assigned, as decided by the referenced Instance's permissions.
    /// </summary>
    [TestClass]
    public class ApiKeyPermissionTests
    {

        /// <summary>
        /// The permissions an Instance must grant explicitly before an ApiKey may be assigned them.
        /// </summary>
        static readonly V1ApiKeyPermission[] Sensitive =
        [
            V1ApiKeyPermission.Read,
            V1ApiKeyPermission.Write,
            V1ApiKeyPermission.Project,
            V1ApiKeyPermission.System,
            V1ApiKeyPermission.Organization,
        ];

        /// <summary>
        /// Builds an Instance in the <c>seq</c> namespace with the given permission entries, or with
        /// <c>spec.permissions</c> unset when given <c>null</c>.
        /// </summary>
        static V1Instance Instance(params V1InstancePermission[]? permissions) => new()
        {
            Metadata = new V1ObjectMeta() { NamespaceProperty = "seq", Name = "seq" },
            Spec = new V1InstanceSpec() { Permissions = permissions },
        };

        /// <summary>
        /// Builds a namespace with the given name and labels.
        /// </summary>
        static V1Namespace Namespace(string name, IDictionary<string, string>? labels = null) => new()
        {
            Metadata = new V1ObjectMeta() { Name = name, Labels = labels },
        };

        /// <summary>
        /// Builds a permission entry granting the given ApiKey permissions to every namespace.
        /// </summary>
        static V1InstancePermission FromAll(V1InstanceApiKeyPermissions apiKeys) => new()
        {
            Namespaces = new V1InstancePermissionNamespaces() { From = V1InstancePermissionNamespaceFrom.All },
            ApiKeys = apiKeys,
        };

        /// <summary>
        /// Returns which of the given permissions the Instance denies an ApiKey in the named namespace.
        /// </summary>
        static List<V1ApiKeyPermission> Denied(V1Instance instance, string ns, params V1ApiKeyPermission[] permissions) =>
            V1ApiKeyController.GetDeniedPermissions(instance, Namespace(ns), permissions);

        /// <summary>
        /// An entry that allows creating ApiKeys but says nothing of assigning permissions still allows Ingest and
        /// Public.
        /// </summary>
        [TestMethod]
        public void IngestAndPublicAreAllowedWhenNotMentioned()
        {
            var instance = Instance(FromAll(new V1InstanceApiKeyPermissions() { Create = true }));
            CollectionAssert.AreEqual(Array.Empty<V1ApiKeyPermission>(), Denied(instance, "app", V1ApiKeyPermission.Ingest, V1ApiKeyPermission.Public));
        }

        /// <summary>
        /// An entry that allows creating ApiKeys but says nothing of assigning permissions denies every sensitive
        /// permission.
        /// </summary>
        [TestMethod]
        public void SensitivePermissionsAreDeniedWhenNotMentioned()
        {
            var instance = Instance(FromAll(new V1InstanceApiKeyPermissions() { Create = true }));
            CollectionAssert.AreEquivalent(Sensitive, Denied(instance, "app", Sensitive));
        }

        /// <summary>
        /// An entry that sets <c>setIngest</c> to <c>false</c> denies Ingest.
        /// </summary>
        [TestMethod]
        public void IngestCanBeDenied()
        {
            var instance = Instance(FromAll(new V1InstanceApiKeyPermissions() { Create = true, SetIngest = false }));
            CollectionAssert.AreEqual(new[] { V1ApiKeyPermission.Ingest }, Denied(instance, "app", V1ApiKeyPermission.Ingest));
        }

        /// <summary>
        /// An entry that sets <c>setRead</c> allows Read, and still denies the System permission it does not mention.
        /// </summary>
        [TestMethod]
        public void SensitivePermissionsCanBeGranted()
        {
            var instance = Instance(FromAll(new V1InstanceApiKeyPermissions() { Create = true, SetRead = true }));
            CollectionAssert.AreEqual(new[] { V1ApiKeyPermission.System }, Denied(instance, "app", V1ApiKeyPermission.Read, V1ApiKeyPermission.System));
        }

        /// <summary>
        /// Matches the labs configuration: the Instance's own namespace and every other namespace may create keys, with
        /// no assignment flags set. App namespaces asking for Ingest keep working; asking for more is refused.
        /// </summary>
        [TestMethod]
        public void FirstMatchingEntryDecides()
        {
            var instance = Instance(
                new V1InstancePermission()
                {
                    Namespaces = new V1InstancePermissionNamespaces() { From = V1InstancePermissionNamespaceFrom.Same },
                    ApiKeys = new V1InstanceApiKeyPermissions() { Create = true, SetSystem = true },
                },
                FromAll(new V1InstanceApiKeyPermissions() { Create = true }));

            CollectionAssert.AreEqual(Array.Empty<V1ApiKeyPermission>(), Denied(instance, "seq", V1ApiKeyPermission.System));
            CollectionAssert.AreEqual(Array.Empty<V1ApiKeyPermission>(), Denied(instance, "sweep-dev1", V1ApiKeyPermission.Ingest));
            CollectionAssert.AreEqual(new[] { V1ApiKeyPermission.System }, Denied(instance, "sweep-dev1", V1ApiKeyPermission.Ingest, V1ApiKeyPermission.System));
        }

        /// <summary>
        /// An entry selecting namespaces by label grants its permissions to a namespace carrying the label, and not to
        /// one without it.
        /// </summary>
        [TestMethod]
        public void SelectorScopesTheGrant()
        {
            var instance = Instance(new V1InstancePermission()
            {
                Namespaces = new V1InstancePermissionNamespaces()
                {
                    From = V1InstancePermissionNamespaceFrom.Selector,
                    Selector = new V1LabelSelector() { MatchLabels = new Dictionary<string, string>() { ["seq-read"] = "true" } },
                },
                ApiKeys = new V1InstanceApiKeyPermissions() { Create = true, SetRead = true },
            });

            var labelled = V1ApiKeyController.GetDeniedPermissions(instance, Namespace("ops", new Dictionary<string, string>() { ["seq-read"] = "true" }), [V1ApiKeyPermission.Read]);
            CollectionAssert.AreEqual(Array.Empty<V1ApiKeyPermission>(), labelled);
            CollectionAssert.AreEqual(new[] { V1ApiKeyPermission.Read }, Denied(instance, "app", V1ApiKeyPermission.Read));
        }

        /// <summary>
        /// Without spec.permissions, the Instance's own namespace may assign anything, as before.
        /// </summary>
        [TestMethod]
        public void DefaultPermissionsAllowEverythingInTheSameNamespace()
        {
            var instance = Instance(null);
            CollectionAssert.AreEqual(Array.Empty<V1ApiKeyPermission>(), Denied(instance, "seq", Sensitive));
        }

        /// <summary>
        /// Undefined is denied even in the Instance's own namespace, where the defaults allow everything else.
        /// </summary>
        [TestMethod]
        public void UndefinedIsAlwaysDenied()
        {
            var instance = Instance(null);
            CollectionAssert.AreEqual(new[] { V1ApiKeyPermission.Undefined }, Denied(instance, "seq", V1ApiKeyPermission.Undefined));
        }

#pragma warning disable CS0618
        /// <summary>
        /// The obsolete Setup permission is granted only when both <c>setProject</c> and <c>setSystem</c> are set, not
        /// by <c>setProject</c> alone.
        /// </summary>
        [TestMethod]
        public void SetupRequiresProjectAndSystem()
        {
            Assert.IsFalse(V1ApiKeyController.IsPermissionGranted(new V1InstanceApiKeyPermissions() { SetProject = true }, V1ApiKeyPermission.Setup));
            Assert.IsTrue(V1ApiKeyController.IsPermissionGranted(new V1InstanceApiKeyPermissions() { SetProject = true, SetSystem = true }, V1ApiKeyPermission.Setup));
        }
#pragma warning restore CS0618

        /// <summary>
        /// A denied permission asked for twice is listed once.
        /// </summary>
        [TestMethod]
        public void DuplicatesAreReportedOnce()
        {
            var instance = Instance(FromAll(new V1InstanceApiKeyPermissions() { Create = true }));
            CollectionAssert.AreEqual(new[] { V1ApiKeyPermission.Read }, Denied(instance, "app", V1ApiKeyPermission.Read, V1ApiKeyPermission.Read));
        }

    }

}
