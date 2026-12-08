using System.Collections.Generic;

using Alethic.Seq.Operator.Instance;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Newtonsoft.Json.Linq;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the conversion of Instance settings between the forms Seq.Api reads them in and the forms the spec and
    /// status use, as observed against Seq 2025.2 and 2026.2.
    /// </summary>
    [TestClass]
    public class InstanceSettingsTests
    {

        /// <summary>
        /// Seq.Api reads <c>NewUserPreferences</c> as a <see cref="JObject"/>, which is converted to a map of strings.
        /// </summary>
        [TestMethod]
        public void ConvertsAJsonObjectToAMapOfStrings()
        {
            var value = JObject.Parse("""{"theme":"dark","pageSize":50,"nested":{"a":true}}""");

            var result = InstanceSettings.ConvertValue<Dictionary<string, string>>(value);

            Assert.IsNotNull(result);
            Assert.AreEqual("dark", result["theme"]);
            Assert.AreEqual("50", result["pageSize"]);
            Assert.AreEqual("""{"a":true}""", result["nested"]);
        }

        /// <summary>
        /// Values of the type asked for pass through, and numbers convert between integer types.
        /// </summary>
        [TestMethod]
        public void ConvertsPrimitives()
        {
            Assert.AreEqual(60000L, InstanceSettings.ConvertValue<long>(60000L));
            Assert.AreEqual(7L, InstanceSettings.ConvertValue<long?>(7));
            Assert.AreEqual(true, InstanceSettings.ConvertValue<bool?>(true));
            Assert.AreEqual("03:00:00", InstanceSettings.ConvertValue<string>("03:00:00"));
            Assert.AreEqual(42L, InstanceSettings.ConvertValue<long>(new JValue(42)));
            Assert.AreEqual("text", InstanceSettings.ConvertValue<string>(new JValue("text")));
        }

        /// <summary>
        /// An unset setting reads as the default.
        /// </summary>
        [TestMethod]
        public void ConvertsNullToTheDefault()
        {
            Assert.IsNull(InstanceSettings.ConvertValue<string>(null));
            Assert.IsNull(InstanceSettings.ConvertValue<bool?>(null));
            Assert.AreEqual(0L, InstanceSettings.ConvertValue<long>(null));
            Assert.IsNull(InstanceSettings.ConvertValue<Dictionary<string, string>>(JValue.CreateNull()));
        }

        /// <summary>
        /// Seq keeps the OpenID Connect scopes as one comma-separated string; it rejects an array with 400.
        /// </summary>
        [TestMethod]
        public void WritesScopesCommaSeparated()
        {
            Assert.AreEqual("openid,profile,email", InstanceSettings.ScopesToSetting(["openid", " profile ", "", "email"]));
        }

        /// <summary>
        /// Scopes read back are split on commas and trimmed, and an unset setting reads as no scopes.
        /// </summary>
        [TestMethod]
        public void ReadsScopesCommaSeparated()
        {
            CollectionAssert.AreEqual(new[] { "openid", "profile", "email" }, InstanceSettings.ScopesFromSetting("openid, profile,,email"));
            Assert.IsNull(InstanceSettings.ScopesFromSetting(null));
        }

        /// <summary>
        /// One provider, or none, is valid.
        /// </summary>
        [TestMethod]
        public void AcceptsOneProviderOrNone()
        {
            Assert.IsNull(InstanceSettings.ValidateAuth(null));
            Assert.IsNull(InstanceSettings.ValidateAuth(new V1InstanceConfAuthenticationSpec() { AutomaticallyProvisionAuthenticatedUsers = true }));
            Assert.IsNull(InstanceSettings.ValidateAuth(new V1InstanceConfAuthenticationSpec() { Oidc = new() }));
        }

        /// <summary>
        /// More than one provider is rejected, rather than the first silently winning.
        /// </summary>
        [TestMethod]
        public void RejectsMoreThanOneProvider()
        {
            var message = InstanceSettings.ValidateAuth(new V1InstanceConfAuthenticationSpec() { Local = new(), Oidc = new() });

            Assert.IsNotNull(message);
            StringAssert.Contains(message, "local");
            StringAssert.Contains(message, "oidc");
        }

        /// <summary>
        /// The in-cluster address uses the Service's port and the cluster's domain.
        /// </summary>
        [TestMethod]
        public void BuildsTheServiceEndpoint()
        {
            Assert.AreEqual("http://seq.logging.svc.cluster.local:80/", InstanceSettings.ServiceEndpoint("seq", "logging", null, 80));
            Assert.AreEqual("http://seq.logging.svc.example.internal:5380/", InstanceSettings.ServiceEndpoint("seq", "logging", "example.internal.", 5380));
        }

    }

}
