using System.Collections.Generic;

using Alethic.Seq.Operator.Shared;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    [TestClass]
    public class AppSettingTests
    {

        static AppSetting FromSecret(string name) => new() { Name = name, ValueFrom = new() { SecretKeyRef = new() { Name = "smtp", Key = "password" } } };

        [TestMethod]
        public void ValidSettings()
        {
            Assert.IsNull(AppSetting.Validate(null, "settings"));
            Assert.IsNull(AppSetting.Validate([], "settings"));
            Assert.IsNull(AppSetting.Validate([new() { Name = "To", Value = "" }, FromSecret("Password")], "settings"));
        }

        [TestMethod]
        public void EachSettingHasANameAndExactlyOneValue()
        {
            Assert.IsNotNull(AppSetting.Validate([new() { Value = "x" }], "settings"));
            Assert.IsNotNull(AppSetting.Validate([new() { Name = "To" }], "settings"));
            Assert.IsNotNull(AppSetting.Validate([new() { Name = "To", Value = "x", ValueFrom = new() { SecretKeyRef = new() { Name = "a", Key = "b" } } }], "settings"));
            Assert.IsNotNull(AppSetting.Validate([new() { Name = "To", ValueFrom = new() }], "settings"));
            Assert.IsNotNull(AppSetting.Validate([new() { Name = "To", ValueFrom = new() { SecretKeyRef = new() { Name = "a" } } }], "settings"));
        }

        [TestMethod]
        public void NamesAreUnique()
        {
            Assert.IsNotNull(AppSetting.Validate([new() { Name = "To", Value = "a" }, new() { Name = "To", Value = "b" }], "settings"));
        }

        [TestMethod]
        public void EmptyIsTheSameAsUnset()
        {
            var actual = new Dictionary<string, string?> { ["To"] = "ops@example.com", ["Port"] = "" };
            var desired = new Dictionary<string, string?> { ["To"] = "ops@example.com" };
            Assert.IsTrue(AppSettingValues.AreEqual(actual, desired));
        }

        [TestMethod]
        public void DifferentValuesDiffer()
        {
            Assert.IsFalse(AppSettingValues.AreEqual(new Dictionary<string, string?> { ["To"] = "a" }, new Dictionary<string, string?> { ["To"] = "b" }));
            Assert.IsFalse(AppSettingValues.AreEqual(new Dictionary<string, string?> { ["To"] = "a" }, new Dictionary<string, string?>()));
            Assert.IsFalse(AppSettingValues.AreEqual(new Dictionary<string, string?>(), new Dictionary<string, string?> { ["To"] = "a" }));
        }

        [TestMethod]
        public void HiddenValueMatchesAnyValueButNone()
        {
            var actual = new Dictionary<string, string?> { ["Password"] = AppSettingValues.SeqPreserve };
            Assert.IsTrue(AppSettingValues.AreEqual(actual, new Dictionary<string, string?> { ["Password"] = "s3cret" }));
            Assert.IsFalse(AppSettingValues.AreEqual(actual, new Dictionary<string, string?>()));
        }

        [TestMethod]
        public void BooleansMatchWhateverTheirCase()
        {
            Assert.IsTrue(AppSettingValues.AreEqual(new Dictionary<string, string?> { ["EnableSsl"] = "True" }, new Dictionary<string, string?> { ["EnableSsl"] = "true" }));
            Assert.IsFalse(AppSettingValues.AreEqual(new Dictionary<string, string?> { ["EnableSsl"] = "True" }, new Dictionary<string, string?> { ["EnableSsl"] = "false" }));
        }

        [TestMethod]
        public void CheckboxWithoutAValueIsFalse()
        {
            var checkboxes = new HashSet<string> { "EnableSsl" };
            var actual = new Dictionary<string, string?> { ["EnableSsl"] = "False" };
            Assert.IsTrue(AppSettingValues.AreEqual(actual, new Dictionary<string, string?>(), checkboxes));
            Assert.IsTrue(AppSettingValues.AreEqual(actual, new Dictionary<string, string?> { ["EnableSsl"] = "" }, checkboxes));
            Assert.IsFalse(AppSettingValues.AreEqual(actual, new Dictionary<string, string?>()));
            Assert.IsFalse(AppSettingValues.AreEqual(new Dictionary<string, string?> { ["EnableSsl"] = "True" }, new Dictionary<string, string?>(), checkboxes));
        }

        [TestMethod]
        public void RedactHidesSecretsAndDropsEmptyValues()
        {
            var actual = new Dictionary<string, string?> { ["To"] = "ops@example.com", ["Host"] = "smtp", ["Password"] = AppSettingValues.SeqPreserve, ["Port"] = "" };
            var redacted = AppSettingValues.Redact(actual, new HashSet<string> { "Host" });

            Assert.AreEqual("ops@example.com", redacted["To"]);
            Assert.AreEqual(AppSettingValues.Redacted, redacted["Host"]);
            Assert.AreEqual(AppSettingValues.Redacted, redacted["Password"]);
            Assert.IsFalse(redacted.ContainsKey("Port"));
        }

        [TestMethod]
        public void HashDependsOnContentAndOrder()
        {
            Assert.AreEqual(AppSettingValues.Hash(["a=1", "b=2"]), AppSettingValues.Hash(["a=1", "b=2"]));
            Assert.AreNotEqual(AppSettingValues.Hash(["a=1", "b=2"]), AppSettingValues.Hash(["a=1", "b=3"]));
            Assert.AreEqual(64, AppSettingValues.Hash(["a=1"]).Length);
        }

        [TestMethod]
        public void FromSecretsListsSecretSettings()
        {
            CollectionAssert.AreEquivalent(new[] { "Password" }, new List<string>(AppSettingValues.FromSecrets([new() { Name = "To", Value = "a" }, FromSecret("Password")])));
            Assert.AreEqual(0, AppSettingValues.FromSecrets(null).Count);
        }

    }

}
