using System.Collections.Generic;
using System.Text;

using Alethic.Seq.Operator.ApiKey;
using Alethic.Seq.Operator.Shared;

using k8s.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Inputs;
using Seq.Api.Model.Security;
using Seq.Api.Model.Shared;

using LogEventLevel = Seq.Api.Model.LogEvents.LogEventLevel;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers how an ApiKey's configuration is applied to the key read from Seq, how its input settings are reported
    /// back, and how its Secret is written.
    /// </summary>
    [TestClass]
    public class ApiKeyApplyTests
    {

        /// <summary>
        /// A key as Seq might return it.
        /// </summary>
        static ApiKeyEntity Existing()
        {
            var key = new ApiKeyEntity()
            {
                Id = "apikey-1",
                Title = "Orders",
                InputSettings = new InputSettingsPart()
                {
                    AppliedProperties = [new EventPropertyPart("Application", "orders"), new EventPropertyPart("Shard", 5)],
                    Filter = new DescriptiveFilterPart(),
                    MinimumLevel = LogEventLevel.Information,
                    UseServerTimestamps = false,
                },
            };
            key.AssignedPermissions.Add(Permission.Ingest);
            key.AssignedPermissions.Add(Permission.Read);
            return key;
        }

        /// <summary>
        /// A configuration matching what Seq has changes nothing, whatever order it lists the permissions in, so the key
        /// is not rewritten on every reconcile.
        /// </summary>
        [TestMethod]
        public void ConfMatchingSeqChangesNothing()
        {
            var conf = new V1ApiKeyConf()
            {
                Permissions = [V1ApiKeyPermission.Read, V1ApiKeyPermission.Ingest],
                InputSettings = new V1ApiKeyInputSettings() { MinimumLevel = V1LogEventLevel.Information, UseServerTimestamps = false },
            };

            Assert.IsFalse(V1ApiKeyController.ApplyToApi(Existing(), "Orders", conf));
            Assert.IsFalse(V1ApiKeyController.ApplyToApi(Existing(), "Orders", null));
        }

        /// <summary>
        /// Input settings that leave out <c>appliedProperties</c> leave Seq's as they are.
        /// </summary>
        [TestMethod]
        public void OmittedAppliedPropertiesAreKept()
        {
            var key = Existing();
            Assert.IsTrue(V1ApiKeyController.ApplyToApi(key, "Orders", new V1ApiKeyConf() { InputSettings = new V1ApiKeyInputSettings() { MinimumLevel = V1LogEventLevel.Warning } }));
            Assert.AreEqual(LogEventLevel.Warning, key.InputSettings.MinimumLevel);
            Assert.AreEqual(2, key.InputSettings.AppliedProperties.Count);
        }

        /// <summary>
        /// Applied properties that are set replace Seq's, and an empty map clears them.
        /// </summary>
        [TestMethod]
        public void AppliedPropertiesReplaceSeqs()
        {
            var key = Existing();
            Assert.IsTrue(V1ApiKeyController.ApplyToApi(key, "Orders", new V1ApiKeyConf() { InputSettings = new V1ApiKeyInputSettings() { AppliedProperties = new() { ["Application"] = "payments" } } }));
            var info = V1ApiKeyController.ToInfo(key.InputSettings);
            Assert.AreEqual(1, info.AppliedProperties!.Count);
            Assert.AreEqual("payments", info.AppliedProperties["Application"]);

            Assert.IsTrue(V1ApiKeyController.ApplyToApi(key, "Orders", new V1ApiKeyConf() { InputSettings = new V1ApiKeyInputSettings() { AppliedProperties = new() } }));
            Assert.AreEqual(0, key.InputSettings.AppliedProperties.Count);
        }

        /// <summary>
        /// Applied properties as Seq has them, given as strings, change nothing.
        /// </summary>
        [TestMethod]
        public void MatchingAppliedPropertiesChangeNothing()
        {
            var key = Existing();
            key.InputSettings.AppliedProperties = [new EventPropertyPart("Application", "orders")];
            Assert.IsFalse(V1ApiKeyController.ApplyToApi(key, "Orders", new V1ApiKeyConf() { InputSettings = new V1ApiKeyInputSettings() { AppliedProperties = new() { ["Application"] = "orders" } } }));
        }

        /// <summary>
        /// A value that is not a string in Seq shows in status as its JSON, rather than failing the reconcile.
        /// </summary>
        [TestMethod]
        public void NonStringAppliedPropertyShowsAsJson()
        {
            var info = V1ApiKeyController.ToInfo(Existing().InputSettings);
            Assert.AreEqual("orders", info.AppliedProperties!["Application"]);
            Assert.AreEqual("5", info.AppliedProperties["Shard"]);
        }

        /// <summary>
        /// Permissions that differ from Seq's replace them.
        /// </summary>
        [TestMethod]
        public void PermissionsReplaceSeqs()
        {
            var key = Existing();
            Assert.IsTrue(V1ApiKeyController.ApplyToApi(key, "Orders", new V1ApiKeyConf() { Permissions = [V1ApiKeyPermission.Ingest] }));
            CollectionAssert.AreEquivalent(new[] { Permission.Ingest }, new List<Permission>(key.AssignedPermissions));
        }

        /// <summary>
        /// A Secret that already holds the endpoint and token is not written again, and a token that is not known does
        /// not clear the one it holds.
        /// </summary>
        [TestMethod]
        public void UnchangedSecretIsNotWritten()
        {
            var secret = new V1Secret()
            {
                Data = new Dictionary<string, byte[]>()
                {
                    ["endpoint"] = Encoding.UTF8.GetBytes("http://seq"),
                    ["token"] = Encoding.UTF8.GetBytes("abc"),
                },
            };

            Assert.IsFalse(V1ApiKeyController.ApplySecretData(secret, "http://seq", null));
            Assert.IsFalse(V1ApiKeyController.ApplySecretData(secret, "http://seq", "abc"));
            Assert.IsNull(secret.StringData);

            Assert.IsTrue(V1ApiKeyController.ApplySecretData(secret, "http://seq2", null));
            Assert.AreEqual("http://seq2", secret.StringData!["endpoint"]);
            Assert.IsFalse(secret.StringData.ContainsKey("token"));
        }

        /// <summary>
        /// A new Secret is given both values in one go.
        /// </summary>
        [TestMethod]
        public void NewSecretGetsEndpointAndToken()
        {
            var secret = new V1Secret();
            Assert.IsTrue(V1ApiKeyController.ApplySecretData(secret, "http://seq", "abc"));
            Assert.AreEqual("http://seq", V1ApiKeyController.ReadSecretValue(secret, "endpoint"));
            Assert.AreEqual("abc", V1ApiKeyController.ReadSecretValue(secret, "token"));
            Assert.IsNull(V1ApiKeyController.ReadSecretValue(new V1Secret(), "token"));
        }


        /// <summary>
        /// A Secret owned by an earlier ApiKey of the same name is not taken for the user's own: its token belongs to
        /// that key, and the garbage collector is about to delete it.
        /// </summary>
        [TestMethod]
        public void SecretOfAnEarlierApiKeyIsNotTheUsers()
        {
            var entity = new V1ApiKey() { Metadata = new V1ObjectMeta() { Name = "key", NamespaceProperty = "apps", Uid = "uid-new" } };
            V1Secret Owned(string kind, string uid) => new V1Secret() { Metadata = new V1ObjectMeta() { Name = "key-seq-apikey", OwnerReferences = [new V1OwnerReference() { ApiVersion = "seq.k8s.datalust.co/v1", Kind = kind, Name = "key", Uid = uid }] } };

            Assert.IsTrue(V1ApiKeyController.IsOwnedByOtherApiKey(Owned("ApiKey", "uid-old"), entity));
            Assert.IsFalse(V1ApiKeyController.IsOwnedByOtherApiKey(Owned("ApiKey", "uid-new"), entity));
            Assert.IsFalse(V1ApiKeyController.IsOwnedByOtherApiKey(Owned("Instance", "uid-old"), entity));
            Assert.IsFalse(V1ApiKeyController.IsOwnedByOtherApiKey(new V1Secret() { Metadata = new V1ObjectMeta() { Name = "mine" } }, entity));
        }

    }

}
