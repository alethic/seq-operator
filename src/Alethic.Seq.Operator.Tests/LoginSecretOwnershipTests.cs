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

        const string InstanceUid = "6a4c2f9e-0000-4000-8000-000000000001";
        const string EarlierInstanceUid = "6a4c2f9e-0000-4000-8000-000000000002";
        const string ClaimUid = "6a4c2f9e-0000-4000-8000-000000000003";
        const string EarlierClaimUid = "6a4c2f9e-0000-4000-8000-000000000004";

        static V1Instance Instance(string uid = InstanceUid) => new V1Instance()
        {
            Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq", Uid = uid },
        }.Initialize();

        static V1PersistentVolumeClaim Claim(string uid = ClaimUid) => new()
        {
            ApiVersion = "v1",
            Kind = "PersistentVolumeClaim",
            Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq-data-seq-server-0", Uid = uid },
        };

        static V1OwnerReference InstanceReference(string uid, string name = "seq") =>
            new() { ApiVersion = "seq.k8s.datalust.co/v1", Kind = "Instance", Name = name, Uid = uid, Controller = true };

        static V1OwnerReference ClaimReference(string uid, string name = "seq-data-seq-server-0") =>
            new() { ApiVersion = "v1", Kind = "PersistentVolumeClaim", Name = name, Uid = uid };

        static V1Secret Secret(params V1OwnerReference[] owners) => new()
        {
            Metadata = new V1ObjectMeta()
            {
                NamespaceProperty = "logging",
                Name = "seq-operator-login",
                OwnerReferences = owners.Length > 0 ? new List<V1OwnerReference>(owners) : null,
            },
        };

        [TestMethod]
        public void NamesTheClaimTheStatefulSetCreates()
        {
            Assert.AreEqual("seq-server", LoginSecretOwnership.StatefulSetName(Instance()));
            Assert.AreEqual("seq-data-seq-server-0", LoginSecretOwnership.DataVolumeClaimName(Instance()));
        }

        [TestMethod]
        public void AdoptsASecretOwnedByTheRetainedClaim()
        {
            Assert.IsTrue(LoginSecretOwnership.IsAdoptable(Secret(ClaimReference(ClaimUid)), Instance()));
        }

        [TestMethod]
        public void AdoptsASecretOwnedByAnEarlierInstanceOfTheSameName()
        {
            Assert.IsTrue(LoginSecretOwnership.IsAdoptable(Secret(InstanceReference(EarlierInstanceUid)), Instance()));
            Assert.IsTrue(LoginSecretOwnership.IsAdoptable(Secret(InstanceReference(EarlierInstanceUid) with { ApiVersion = "seq.k8s.datalust.co/v1alpha1" }), Instance()));
        }

        [TestMethod]
        public void LeavesAUserSuppliedSecretAlone()
        {
            Assert.IsFalse(LoginSecretOwnership.IsAdoptable(Secret(), Instance()));
            Assert.IsFalse(LoginSecretOwnership.IsAdoptable(Secret(new V1OwnerReference() { ApiVersion = "apps/v1", Kind = "Deployment", Name = "seq", Uid = EarlierInstanceUid }), Instance()));
        }

        [TestMethod]
        public void LeavesSecretsOfOtherInstancesAndClaimsAlone()
        {
            Assert.IsFalse(LoginSecretOwnership.IsAdoptable(Secret(InstanceReference(EarlierInstanceUid, "other")), Instance()));
            Assert.IsFalse(LoginSecretOwnership.IsAdoptable(Secret(ClaimReference(ClaimUid, "seq-data-other-server-0")), Instance()));
        }

        [TestMethod]
        public void DoesNotAdoptWhatItAlreadyOwns()
        {
            Assert.IsFalse(LoginSecretOwnership.IsAdoptable(Secret(InstanceReference(InstanceUid), ClaimReference(ClaimUid)), Instance()));
        }

        [TestMethod]
        public void IsOwnedByTheInstanceAloneUntilTheClaimExists()
        {
            var secret = Secret(InstanceReference(InstanceUid));

            Assert.IsFalse(LoginSecretOwnership.ApplyOwners(secret, Instance(), null));
            Assert.AreEqual(1, secret.Metadata.OwnerReferences.Count);
        }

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

        [TestMethod]
        public void ReplacesAClaimThatHasSinceBeenRecreated()
        {
            var secret = Secret(InstanceReference(InstanceUid), ClaimReference(EarlierClaimUid));

            Assert.IsTrue(LoginSecretOwnership.ApplyOwners(secret, Instance(), Claim()));
            Assert.IsFalse(secret.Metadata.OwnerReferences.Any(i => i.Uid == EarlierClaimUid));
            Assert.IsTrue(secret.Metadata.OwnerReferences.Any(i => i.Uid == ClaimUid));
        }

        [TestMethod]
        public void LeavesOtherOwnersInPlace()
        {
            var other = new V1OwnerReference() { ApiVersion = "example.com/v1", Kind = "Backup", Name = "nightly", Uid = "6a4c2f9e-0000-4000-8000-000000000009" };
            var secret = Secret(InstanceReference(EarlierInstanceUid), other);

            LoginSecretOwnership.ApplyOwners(secret, Instance(), Claim());
            Assert.IsTrue(secret.Metadata.OwnerReferences.Contains(other));
        }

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
