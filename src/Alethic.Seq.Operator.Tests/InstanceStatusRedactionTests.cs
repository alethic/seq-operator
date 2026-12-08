using Alethic.Seq.Operator.Instance;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the redaction of SSO secrets read back from Seq before they are written to an Instance's status, which
    /// anyone with the view role can read.
    /// </summary>
    [TestClass]
    public class InstanceStatusRedactionTests
    {

        /// <summary>
        /// An Entra client key is replaced by the redacted value, and the client ID is kept.
        /// </summary>
        [TestMethod]
        public void RedactsEntraClientKey()
        {
            var info = new V1InstanceInfo()
            {
                Auth = new V1InstanceConfAuthenticationSpec()
                {
                    Entra = new V1InstanceConfAuthenticationSpec.EntraAuth() { ClientId = "client", ClientKey = "hunter2" },
                },
            };

            V1InstanceController.RedactSecrets(info);

            Assert.AreEqual(V1InstanceController.RedactedValue, info.Auth.Entra.ClientKey);
            Assert.AreEqual("client", info.Auth.Entra.ClientId);
        }

        /// <summary>
        /// An OIDC client secret is replaced by the redacted value, and the client ID and authority are kept.
        /// </summary>
        [TestMethod]
        public void RedactsOidcClientSecret()
        {
            var info = new V1InstanceInfo()
            {
                Auth = new V1InstanceConfAuthenticationSpec()
                {
                    Oidc = new V1InstanceConfAuthenticationSpec.OidcAuth() { ClientId = "client", ClientSecret = "hunter2", Authority = "https://login.example.com" },
                },
            };

            V1InstanceController.RedactSecrets(info);

            Assert.AreEqual(V1InstanceController.RedactedValue, info.Auth.Oidc.ClientSecret);
            Assert.AreEqual("client", info.Auth.Oidc.ClientId);
            Assert.AreEqual("https://login.example.com", info.Auth.Oidc.Authority);
        }

        /// <summary>
        /// An unset secret stays unset, so status still shows whether one has been configured.
        /// </summary>
        [TestMethod]
        public void LeavesUnsetSecretsUnset()
        {
            var info = new V1InstanceInfo()
            {
                Auth = new V1InstanceConfAuthenticationSpec()
                {
                    Oidc = new V1InstanceConfAuthenticationSpec.OidcAuth() { ClientId = "client", ClientSecret = "" },
                },
            };

            V1InstanceController.RedactSecrets(info);

            Assert.AreEqual("", info.Auth.Oidc.ClientSecret);
        }

        /// <summary>
        /// Info without authentication settings is returned as it is.
        /// </summary>
        [TestMethod]
        public void ToleratesNoAuth()
        {
            var info = new V1InstanceInfo();
            Assert.AreSame(info, V1InstanceController.RedactSecrets(info));
            Assert.IsNull(info.Auth);
        }

    }

}
