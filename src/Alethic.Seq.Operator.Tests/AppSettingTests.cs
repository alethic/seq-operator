using System.Collections.Generic;

using Alethic.Seq.Operator.Shared;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the validation of app settings, and how app setting values are compared, redacted and hashed.
    /// </summary>
    [TestClass]
    public class AppSettingTests
    {

        /// <summary>
        /// Builds a setting whose value is read from a key of a Secret.
        /// </summary>
        static AppSetting FromSecret(string name) => new() { Name = name, ValueFrom = new() { SecretKeyRef = new() { Name = "smtp", Key = "password" } } };

        /// <summary>
        /// No settings, an empty list, and settings with a literal value, even an empty one, or a Secret reference pass
        /// validation.
        /// </summary>
        [TestMethod]
        public void ValidSettings()
        {
            Assert.IsNull(AppSetting.Validate(null, "settings"));
            Assert.IsNull(AppSetting.Validate([], "settings"));
            Assert.IsNull(AppSetting.Validate([new() { Name = "To", Value = "" }, FromSecret("Password")], "settings"));
        }

        /// <summary>
        /// A setting is rejected without a name, without a value, with both a literal value and a Secret reference,
        /// with a <c>valueFrom</c> that names no Secret key, or with a Secret key reference missing its key.
        /// </summary>
        [TestMethod]
        public void EachSettingHasANameAndExactlyOneValue()
        {
            Assert.IsNotNull(AppSetting.Validate([new() { Value = "x" }], "settings"));
            Assert.IsNotNull(AppSetting.Validate([new() { Name = "To" }], "settings"));
            Assert.IsNotNull(AppSetting.Validate([new() { Name = "To", Value = "x", ValueFrom = new() { SecretKeyRef = new() { Name = "a", Key = "b" } } }], "settings"));
            Assert.IsNotNull(AppSetting.Validate([new() { Name = "To", ValueFrom = new() }], "settings"));
            Assert.IsNotNull(AppSetting.Validate([new() { Name = "To", ValueFrom = new() { SecretKeyRef = new() { Name = "a" } } }], "settings"));
        }

        /// <summary>
        /// Two settings with the same name are rejected.
        /// </summary>
        [TestMethod]
        public void NamesAreUnique()
        {
            Assert.IsNotNull(AppSetting.Validate([new() { Name = "To", Value = "a" }, new() { Name = "To", Value = "b" }], "settings"));
        }

        /// <summary>
        /// A setting Seq holds empty matches desired settings that leave it out.
        /// </summary>
        [TestMethod]
        public void EmptyIsTheSameAsUnset()
        {
            var actual = new Dictionary<string, string?> { ["To"] = "ops@example.com", ["Port"] = "" };
            var desired = new Dictionary<string, string?> { ["To"] = "ops@example.com" };
            Assert.IsTrue(AppSettingValues.AreEqual(actual, desired));
        }

        /// <summary>
        /// Settings differ when a value differs, or when a setting is on only one side.
        /// </summary>
        [TestMethod]
        public void DifferentValuesDiffer()
        {
            Assert.IsFalse(AppSettingValues.AreEqual(new Dictionary<string, string?> { ["To"] = "a" }, new Dictionary<string, string?> { ["To"] = "b" }));
            Assert.IsFalse(AppSettingValues.AreEqual(new Dictionary<string, string?> { ["To"] = "a" }, new Dictionary<string, string?>()));
            Assert.IsFalse(AppSettingValues.AreEqual(new Dictionary<string, string?>(), new Dictionary<string, string?> { ["To"] = "a" }));
        }

        /// <summary>
        /// A value Seq does not return matches any desired value, but not desired settings that leave it out.
        /// </summary>
        [TestMethod]
        public void HiddenValueMatchesAnyValueButNone()
        {
            var actual = new Dictionary<string, string?> { ["Password"] = AppSettingValues.SeqPreserve };
            Assert.IsTrue(AppSettingValues.AreEqual(actual, new Dictionary<string, string?> { ["Password"] = "s3cret" }));
            Assert.IsFalse(AppSettingValues.AreEqual(actual, new Dictionary<string, string?>()));
        }

        /// <summary>
        /// Boolean values match whatever their case, but true does not match false.
        /// </summary>
        [TestMethod]
        public void BooleansMatchWhateverTheirCase()
        {
            Assert.IsTrue(AppSettingValues.AreEqual(new Dictionary<string, string?> { ["EnableSsl"] = "True" }, new Dictionary<string, string?> { ["EnableSsl"] = "true" }));
            Assert.IsFalse(AppSettingValues.AreEqual(new Dictionary<string, string?> { ["EnableSsl"] = "True" }, new Dictionary<string, string?> { ["EnableSsl"] = "false" }));
        }

        /// <summary>
        /// A known checkbox left out or empty matches Seq's False, a setting not known to be a checkbox does not, and
        /// Seq's True does not match a checkbox left out.
        /// </summary>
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

        /// <summary>
        /// Redaction keeps plain values, replaces those read from a Secret and those Seq does not return with the
        /// redacted marker, and drops empty ones.
        /// </summary>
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

        /// <summary>
        /// The hash is the same for the same lines, differs when a line differs, and is 64 characters long.
        /// </summary>
        [TestMethod]
        public void HashDependsOnContentAndOrder()
        {
            Assert.AreEqual(AppSettingValues.Hash(["a=1", "b=2"]), AppSettingValues.Hash(["a=1", "b=2"]));
            Assert.AreNotEqual(AppSettingValues.Hash(["a=1", "b=2"]), AppSettingValues.Hash(["a=1", "b=3"]));
            Assert.AreEqual(64, AppSettingValues.Hash(["a=1"]).Length);
        }

        /// <summary>
        /// Only the settings read from a Secret are listed as such, and none are for no settings.
        /// </summary>
        [TestMethod]
        public void FromSecretsListsSecretSettings()
        {
            CollectionAssert.AreEquivalent(new[] { "Password" }, new List<string>(AppSettingValues.FromSecrets([new() { Name = "To", Value = "a" }, FromSecret("Password")])));
            Assert.AreEqual(0, AppSettingValues.FromSecrets(null).Count);
        }

    }

}
