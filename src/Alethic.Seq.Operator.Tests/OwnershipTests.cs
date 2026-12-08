using System.Collections.Generic;

using Alethic.Seq.Operator.Instance;

using k8s;
using k8s.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Objects the operator created before v1 carry owner references naming <c>seq.k8s.datalust.co/v1alpha1</c>. The
    /// operator now reads its Instances as v1, and must still recognise those objects as its own.
    /// </summary>
    [TestClass]
    public class OwnershipTests
    {

        /// <summary>
        /// The UID of the Instance.
        /// </summary>
        const string Uid = "6a4c2f9e-0000-4000-8000-000000000001";

        /// <summary>
        /// Builds the Instance, as the operator now reads it under v1.
        /// </summary>
        static V1Instance Instance() => new V1Instance()
        {
            Metadata = new V1ObjectMeta() { NamespaceProperty = "seq", Name = "seq", Uid = Uid },
        }.Initialize();

        /// <summary>
        /// Builds a Secret owned by an Instance named <c>seq</c>, with the given API version and UID in its owner
        /// reference.
        /// </summary>
        static V1Secret OwnedBy(string apiVersion, string uid) => new()
        {
            Metadata = new V1ObjectMeta()
            {
                NamespaceProperty = "seq",
                Name = "seq-operator-login",
                OwnerReferences = new List<V1OwnerReference>()
                {
                    new() { ApiVersion = apiVersion, Kind = "Instance", Name = "seq", Uid = uid },
                },
            },
        };

        /// <summary>
        /// Documents why <see cref="OwnershipExtensions.IsOwnedByEntity"/> exists: the client's own check fails here.
        /// </summary>
        [TestMethod]
        public void ClientIsOwnedByRejectsAnOlderApiVersion()
        {
            Assert.IsFalse(OwnedBy("seq.k8s.datalust.co/v1alpha1", Uid).IsOwnedBy(Instance()));
        }

        /// <summary>
        /// A reference written under v1alpha1 with the Instance's UID is recognised as the Instance's.
        /// </summary>
        [TestMethod]
        public void RecognisesReferencesWrittenUnderV1alpha1()
        {
            Assert.IsTrue(OwnedBy("seq.k8s.datalust.co/v1alpha1", Uid).IsOwnedByEntity(Instance()));
        }

        /// <summary>
        /// A reference written under v1 with the Instance's UID is recognised as the Instance's.
        /// </summary>
        [TestMethod]
        public void RecognisesReferencesWrittenUnderV1()
        {
            Assert.IsTrue(OwnedBy("seq.k8s.datalust.co/v1", Uid).IsOwnedByEntity(Instance()));
        }

        /// <summary>
        /// A Secret owned by another UID, or by nothing, is not recognised as the Instance's.
        /// </summary>
        [TestMethod]
        public void RejectsAnotherOwner()
        {
            Assert.IsFalse(OwnedBy("seq.k8s.datalust.co/v1", "6a4c2f9e-0000-4000-8000-000000000002").IsOwnedByEntity(Instance()));
            Assert.IsFalse(new V1Secret() { Metadata = new V1ObjectMeta() { Name = "unowned" } }.IsOwnedByEntity(Instance()));
        }

        /// <summary>
        /// Refreshing rewrites the Instance's v1alpha1 reference to v1, keeping its UID, so the client's own check
        /// recognises it.
        /// </summary>
        [TestMethod]
        public void RefreshRewritesTheOwnersReferenceToV1()
        {
            var secret = OwnedBy("seq.k8s.datalust.co/v1alpha1", Uid);
            secret.RefreshOwnerReference(Instance());

            Assert.AreEqual("seq.k8s.datalust.co/v1", secret.Metadata.OwnerReferences[0].ApiVersion);
            Assert.AreEqual(Uid, secret.Metadata.OwnerReferences[0].Uid);
            Assert.IsTrue(secret.IsOwnedBy(Instance()));
        }

        /// <summary>
        /// Refreshing leaves a reference to another owner at its own API version.
        /// </summary>
        [TestMethod]
        public void RefreshLeavesOtherOwnersAlone()
        {
            var secret = OwnedBy("example.com/v1beta1", "6a4c2f9e-0000-4000-8000-000000000002");
            secret.RefreshOwnerReference(Instance());

            Assert.AreEqual("example.com/v1beta1", secret.Metadata.OwnerReferences[0].ApiVersion);
        }

    }

}
