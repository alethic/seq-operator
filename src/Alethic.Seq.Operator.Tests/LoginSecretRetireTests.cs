using System.Collections.Generic;
using System.Text;

using Alethic.Seq.Operator.Instance;

using k8s.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// A login Secret the operator created under an earlier name may hold the only admin password Seq's data volume
    /// accepts, so it is deleted only once the current login Secret holds the same credentials.
    /// </summary>
    [TestClass]
    public class LoginSecretRetireTests
    {

        /// <summary>
        /// Builds a Secret holding the given values.
        /// </summary>
        static V1Secret Secret(string? password, string? firstRun = null)
        {
            var data = new Dictionary<string, byte[]>() { ["username"] = Encoding.UTF8.GetBytes("admin") };
            if (password is not null)
                data["password"] = Encoding.UTF8.GetBytes(password);
            if (firstRun is not null)
                data["firstRun"] = Encoding.UTF8.GetBytes(firstRun);

            return new V1Secret() { Metadata = new V1ObjectMeta() { Name = "secret" }, Data = data };
        }

        /// <summary>
        /// A Secret created from the previous one, with the same credentials, retires it.
        /// </summary>
        [TestMethod]
        public void RetiresWhenTheCurrentSecretHoldsTheSameCredentials()
        {
            Assert.IsTrue(LoginSecretOwnership.CanRetire(Secret("p", "f"), Secret("p", "f")));
            Assert.IsTrue(LoginSecretOwnership.CanRetire(Secret("p"), Secret("p", "f")));
        }

        /// <summary>
        /// A Secret the user supplied with another password does not retire the one Seq was set up with.
        /// </summary>
        [TestMethod]
        public void KeepsWhenThePasswordDiffers()
        {
            Assert.IsFalse(LoginSecretOwnership.CanRetire(Secret("p", "f"), Secret("other")));
            Assert.IsFalse(LoginSecretOwnership.CanRetire(Secret("p"), Secret(null)));
        }

        /// <summary>
        /// Seq may still hold the first-run password, if the operator never changed it, so the current Secret must
        /// hold that too.
        /// </summary>
        [TestMethod]
        public void KeepsWhenTheFirstRunPasswordIsLost()
        {
            Assert.IsFalse(LoginSecretOwnership.CanRetire(Secret("p", "f"), Secret("p")));
            Assert.IsFalse(LoginSecretOwnership.CanRetire(Secret("p", "f"), Secret("p", "g")));
        }

        /// <summary>
        /// A Secret without a password never unlocked anything, and can go.
        /// </summary>
        [TestMethod]
        public void RetiresASecretWithoutAPassword()
        {
            Assert.IsTrue(LoginSecretOwnership.CanRetire(Secret(null), Secret("other")));
            Assert.IsTrue(LoginSecretOwnership.CanRetire(new V1Secret(), Secret("other")));
        }

    }

}
