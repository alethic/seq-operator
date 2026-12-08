using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;

using k8s;
using k8s.Models;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Seq never returns the license text, the Entra client key or the OpenID Connect client secret, so the operator
    /// records a hash of where each was read from, and sends one only when that changes.
    /// </summary>
    [TestClass]
    public class InstanceAppliedHashTests
    {

        /// <summary>
        /// Builds an Instance naming the given remote endpoint, or deployed if none.
        /// </summary>
        static V1Instance Instance(string? remote = null) => new V1Instance()
        {
            Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq" },
            Spec = new V1InstanceSpec() { Remote = remote is null ? null : new V1InstanceRemoteSpec() { Endpoint = remote } },
        }.Initialize();

        /// <summary>
        /// A value never sent needs sending; once recorded it does not, until its source changes.
        /// </summary>
        [TestMethod]
        public void SendsOnlyWhenTheSourceChanges()
        {
            var instance = Instance();
            var hash = V1InstanceController.AppliedHash(instance, V1InstanceController.LicenseHashName, "ref=seq-license/license@1");

            Assert.IsTrue(V1InstanceController.NeedsApply(instance, V1InstanceController.LicenseHashName, hash));

            V1InstanceController.RecordApplied(instance, V1InstanceController.LicenseHashName, hash);
            Assert.IsFalse(V1InstanceController.NeedsApply(instance, V1InstanceController.LicenseHashName, hash));

            var changed = V1InstanceController.AppliedHash(instance, V1InstanceController.LicenseHashName, "ref=seq-license/license@2");
            Assert.IsTrue(V1InstanceController.NeedsApply(instance, V1InstanceController.LicenseHashName, changed));
        }

        /// <summary>
        /// Pointing the Instance at another Seq sends the value again: the new Seq has never had it.
        /// </summary>
        [TestMethod]
        public void SendsAgainToAnotherSeq()
        {
            var deployed = V1InstanceController.AppliedHash(Instance(), V1InstanceController.OidcClientSecretHashName, "ref=oidc/secret@1");
            var remote = V1InstanceController.AppliedHash(Instance("https://seq.example.com"), V1InstanceController.OidcClientSecretHashName, "ref=oidc/secret@1");

            Assert.AreNotEqual(deployed, remote);
        }

        /// <summary>
        /// Recording no hash forgets the one recorded, and leaves no empty map behind.
        /// </summary>
        [TestMethod]
        public void ForgetsAValueNoLongerGiven()
        {
            var instance = Instance();
            V1InstanceController.RecordApplied(instance, V1InstanceController.EntraClientKeyHashName, "abc");
            V1InstanceController.RecordApplied(instance, V1InstanceController.EntraClientKeyHashName, null);

            Assert.IsNull(instance.Status.LastAppliedHashes);
        }

        /// <summary>
        /// Seq reads secret settings back as empty, so status shows one the operator has sent as set.
        /// </summary>
        [TestMethod]
        public void ShowsSentSecretsAsSet()
        {
            var info = new V1InstanceInfo()
            {
                Auth = new V1InstanceConfAuthenticationSpec()
                {
                    Entra = new V1InstanceConfAuthenticationSpec.EntraAuth() { ClientId = "client", ClientKey = null },
                },
            };

            V1InstanceController.RedactSecrets(info, new Dictionary<string, string>() { [V1InstanceController.EntraClientKeyHashName] = "abc" });

            Assert.AreEqual(V1InstanceController.RedactedValue, info.Auth.Entra.ClientKey);
        }

        /// <summary>
        /// Builds a lookup service over a namespace holding only the given Secret.
        /// </summary>
        static LookupService Lookup(V1Secret? secret)
        {
            var kube = FakeKubernetesClient.Create((type, name, ns) => type == typeof(V1Secret) && secret is not null && name == secret.Name() ? secret : null);
            return new LookupService(kube, new MemoryCache(new MemoryCacheOptions()));
        }

        /// <summary>
        /// A key reference that does not say it is optional is required, as Kubernetes treats it: a missing Secret or
        /// key is an error.
        /// </summary>
        [TestMethod]
        public async Task UnsetOptionalIsRequired()
        {
            var lookup = Lookup(new V1Secret() { Metadata = new V1ObjectMeta() { Name = "present" }, Data = new Dictionary<string, byte[]>() });

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => lookup.ResolveSecretKeySelectorAsync(new V1SecretKeySelector() { Name = "missing", Key = "k" }, "logging", CancellationToken.None));
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => lookup.ResolveSecretKeySelectorAsync(new V1SecretKeySelector() { Name = "present", Key = "k" }, "logging", CancellationToken.None));
        }

        /// <summary>
        /// A key reference marked optional reads a missing Secret or key as no value.
        /// </summary>
        [TestMethod]
        public async Task OptionalMayBeMissing()
        {
            var lookup = Lookup(new V1Secret() { Metadata = new V1ObjectMeta() { Name = "present" }, Data = new Dictionary<string, byte[]>() { ["k"] = Encoding.UTF8.GetBytes("v") } });

            Assert.IsNull(await lookup.ResolveSecretKeySelectorAsync(new V1SecretKeySelector() { Name = "missing", Key = "k", Optional = true }, "logging", CancellationToken.None));
            Assert.IsNull(await lookup.ResolveSecretKeySelectorAsync(new V1SecretKeySelector() { Name = "present", Key = "other", Optional = true }, "logging", CancellationToken.None));
            CollectionAssert.AreEqual(Encoding.UTF8.GetBytes("v"), await lookup.ResolveSecretKeySelectorAsync(new V1SecretKeySelector() { Name = "present", Key = "k" }, "logging", CancellationToken.None));
        }

    }

}
