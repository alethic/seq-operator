using System.Collections.Generic;
using System.Linq;

using Alethic.Seq.Operator.Instance;

using k8s;
using k8s.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// A deployed Instance's data volume is retained when the Instance is deleted, so its login Secret, which holds
    /// the only password that volume accepts, has to be retained with it and adopted by an Instance recreated with the
    /// same name.
    /// </summary>
    [TestClass]
    public class LoginSecretOwnershipTests
    {

        /// <summary>
        /// The UID of the current Instance.
        /// </summary>
        const string InstanceUid = "6a4c2f9e-0000-4000-8000-000000000001";
        /// <summary>
        /// The UID of an earlier, deleted Instance of the same name.
        /// </summary>
        const string EarlierInstanceUid = "6a4c2f9e-0000-4000-8000-000000000002";
        /// <summary>
        /// The UID of the current data volume claim.
        /// </summary>
        const string ClaimUid = "6a4c2f9e-0000-4000-8000-000000000003";
        /// <summary>
        /// The UID of an earlier data volume claim, since deleted and recreated.
        /// </summary>
        const string EarlierClaimUid = "6a4c2f9e-0000-4000-8000-000000000004";

        /// <summary>
        /// Builds the <c>logging/seq</c> Instance with the given UID.
        /// </summary>
        static V1Instance Instance(string uid = InstanceUid) => new V1Instance()
        {
            Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq", Uid = uid },
        }.Initialize();

        /// <summary>
        /// Builds the Instance's data volume claim with the given UID.
        /// </summary>
        static V1PersistentVolumeClaim Claim(string uid = ClaimUid) => new()
        {
            ApiVersion = "v1",
            Kind = "PersistentVolumeClaim",
            Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq-data-seq-server-0", Uid = uid },
        };

        /// <summary>
        /// Builds a controller owner reference to an Instance with the given UID and name.
        /// </summary>
        static V1OwnerReference InstanceReference(string uid, string name = "seq") =>
            new() { ApiVersion = "seq.k8s.datalust.co/v1", Kind = "Instance", Name = name, Uid = uid, Controller = true };

        /// <summary>
        /// Builds an owner reference to a persistent volume claim with the given UID and name.
        /// </summary>
        static V1OwnerReference ClaimReference(string uid, string name = "seq-data-seq-server-0") =>
            new() { ApiVersion = "v1", Kind = "PersistentVolumeClaim", Name = name, Uid = uid };

        /// <summary>
        /// Builds the login Secret with the given owners, or with none.
        /// </summary>
        static V1Secret Secret(params V1OwnerReference[] owners) => new()
        {
            Metadata = new V1ObjectMeta()
            {
                NamespaceProperty = "logging",
                Name = "seq-operator-login",
                OwnerReferences = owners.Length > 0 ? new List<V1OwnerReference>(owners) : null,
            },
        };

        /// <summary>
        /// The StatefulSet is named after the Instance, and the data volume claim as the StatefulSet creates it for its
        /// first pod.
        /// </summary>
        [TestMethod]
        public void NamesTheClaimTheStatefulSetCreates()
        {
            Assert.AreEqual("seq-server", LoginSecretOwnership.StatefulSetName(Instance()));
            Assert.AreEqual("seq-data-seq-server-0", LoginSecretOwnership.DataVolumeClaimName(Instance()));
        }

        /// <summary>
        /// A Secret owned by the Instance's data volume claim may be adopted.
        /// </summary>
        [TestMethod]
        public void AdoptsASecretOwnedByTheRetainedClaim()
        {
            Assert.IsTrue(LoginSecretOwnership.IsAdoptable(Secret(ClaimReference(ClaimUid)), Instance()));
        }

        /// <summary>
        /// A Secret owned by an earlier Instance of the same name may be adopted, whether its reference was written
        /// under v1 or v1alpha1.
        /// </summary>
        [TestMethod]
        public void AdoptsASecretOwnedByAnEarlierInstanceOfTheSameName()
        {
            Assert.IsTrue(LoginSecretOwnership.IsAdoptable(Secret(InstanceReference(EarlierInstanceUid)), Instance()));
            Assert.IsTrue(LoginSecretOwnership.IsAdoptable(Secret(InstanceReference(EarlierInstanceUid) with { ApiVersion = "seq.k8s.datalust.co/v1alpha1" }), Instance()));
        }

        /// <summary>
        /// A Secret with no owners, or owned by something other than an Instance or a claim, is not adopted.
        /// </summary>
        [TestMethod]
        public void LeavesAUserSuppliedSecretAlone()
        {
            Assert.IsFalse(LoginSecretOwnership.IsAdoptable(Secret(), Instance()));
            Assert.IsFalse(LoginSecretOwnership.IsAdoptable(Secret(new V1OwnerReference() { ApiVersion = "apps/v1", Kind = "Deployment", Name = "seq", Uid = EarlierInstanceUid }), Instance()));
        }

        /// <summary>
        /// A Secret owned by an Instance or a claim of another name is not adopted.
        /// </summary>
        [TestMethod]
        public void LeavesSecretsOfOtherInstancesAndClaimsAlone()
        {
            Assert.IsFalse(LoginSecretOwnership.IsAdoptable(Secret(InstanceReference(EarlierInstanceUid, "other")), Instance()));
            Assert.IsFalse(LoginSecretOwnership.IsAdoptable(Secret(ClaimReference(ClaimUid, "seq-data-other-server-0")), Instance()));
        }

        /// <summary>
        /// A Secret the Instance already owns, with its claim, is not adopted again.
        /// </summary>
        [TestMethod]
        public void DoesNotAdoptWhatItAlreadyOwns()
        {
            Assert.IsFalse(LoginSecretOwnership.IsAdoptable(Secret(InstanceReference(InstanceUid), ClaimReference(ClaimUid)), Instance()));
        }

        /// <summary>
        /// Before the data volume claim exists, the Secret keeps the Instance as its only owner, and nothing changes.
        /// </summary>
        [TestMethod]
        public void IsOwnedByTheInstanceAloneUntilTheClaimExists()
        {
            var secret = Secret(InstanceReference(InstanceUid));

            Assert.IsFalse(LoginSecretOwnership.ApplyOwners(secret, Instance(), null));
            Assert.AreEqual(1, secret.Metadata.OwnerReferences.Count);
        }

        /// <summary>
        /// Once the claim exists it is added as a second owner that neither controls the Secret nor blocks its
        /// deletion, and applying the owners again changes nothing.
        /// </summary>
        [TestMethod]
        public void AddsTheClaimOnceItExists()
        {
            var secret = Secret(InstanceReference(InstanceUid));

            Assert.IsTrue(LoginSecretOwnership.ApplyOwners(secret, Instance(), Claim()));
            Assert.AreEqual(2, secret.Metadata.OwnerReferences.Count);

            var claim = secret.Metadata.OwnerReferences.Single(i => i.Uid == ClaimUid);
            Assert.AreEqual("v1", claim.ApiVersion);
            Assert.AreEqual("PersistentVolumeClaim", claim.Kind);
            Assert.AreEqual("seq-data-seq-server-0", claim.Name);
            Assert.AreNotEqual(true, claim.Controller);
            Assert.AreNotEqual(true, claim.BlockOwnerDeletion);

            // and leaves it there
            Assert.IsFalse(LoginSecretOwnership.ApplyOwners(secret, Instance(), Claim()));
        }

        /// <summary>
        /// Adopting a Secret replaces the earlier Instance's reference with the current Instance's, keeps the claim,
        /// and leaves at most one controller.
        /// </summary>
        [TestMethod]
        public void AdoptionReplacesTheEarlierInstance()
        {
            var secret = Secret(InstanceReference(EarlierInstanceUid), ClaimReference(ClaimUid));

            Assert.IsTrue(LoginSecretOwnership.ApplyOwners(secret, Instance(), Claim()));
            Assert.IsTrue(secret.IsOwnedByEntity(Instance()));
            Assert.IsFalse(secret.Metadata.OwnerReferences.Any(i => i.Uid == EarlierInstanceUid));
            Assert.IsTrue(secret.Metadata.OwnerReferences.Any(i => i.Uid == ClaimUid));

            // only one owner may be the controller
            Assert.IsTrue(secret.Metadata.OwnerReferences.Count(i => i.Controller == true) <= 1);
        }

        /// <summary>
        /// A reference to an earlier claim is replaced by one to the current claim.
        /// </summary>
        [TestMethod]
        public void ReplacesAClaimThatHasSinceBeenRecreated()
        {
            var secret = Secret(InstanceReference(InstanceUid), ClaimReference(EarlierClaimUid));

            Assert.IsTrue(LoginSecretOwnership.ApplyOwners(secret, Instance(), Claim()));
            Assert.IsFalse(secret.Metadata.OwnerReferences.Any(i => i.Uid == EarlierClaimUid));
            Assert.IsTrue(secret.Metadata.OwnerReferences.Any(i => i.Uid == ClaimUid));
        }

        /// <summary>
        /// Owners other than the Instance and its claim are kept when the owners are applied.
        /// </summary>
        [TestMethod]
        public void LeavesOtherOwnersInPlace()
        {
            var other = new V1OwnerReference() { ApiVersion = "example.com/v1", Kind = "Backup", Name = "nightly", Uid = "6a4c2f9e-0000-4000-8000-000000000009" };
            var secret = Secret(InstanceReference(EarlierInstanceUid), other);

            LoginSecretOwnership.ApplyOwners(secret, Instance(), Claim());
            Assert.IsTrue(secret.Metadata.OwnerReferences.Contains(other));
        }

        /// <summary>
        /// The message for rejected credentials names the login Secret and the data volume claim, and mentions a
        /// different admin password.
        /// </summary>
        [TestMethod]
        public void RejectedLoginNamesTheSecretAndTheVolume()
        {
            var message = LoginSecretOwnership.CredentialsRejectedMessage(
                Instance(),
                new V1SecretReference() { Name = "seq-operator-login" });

            StringAssert.Contains(message, "logging/seq-operator-login");
            StringAssert.Contains(message, "logging/seq-data-seq-server-0");
            StringAssert.Contains(message, "different admin password");
        }

    }

}
