using k8s.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the rule that a Secret reference may only name the namespace of the resource holding it.
    /// </summary>
    [TestClass]
    public class SecretReferenceTests
    {

        /// <summary>
        /// A reference with no namespace, or an empty one, is not cross-namespace.
        /// </summary>
        [TestMethod]
        public void NoNamespaceIsLocal()
        {
            Assert.IsFalse(LookupService.IsCrossNamespace(new V1SecretReference() { Name = "login" }, "seq"));
            Assert.IsFalse(LookupService.IsCrossNamespace(new V1SecretReference() { Name = "login", NamespaceProperty = "" }, "seq"));
        }

        /// <summary>
        /// A reference naming the namespace of the resource holding it is not cross-namespace.
        /// </summary>
        [TestMethod]
        public void SameNamespaceIsLocal()
        {
            Assert.IsFalse(LookupService.IsCrossNamespace(new V1SecretReference() { Name = "login", NamespaceProperty = "seq" }, "seq"));
        }

        /// <summary>
        /// A reference naming another namespace is cross-namespace, and so refused.
        /// </summary>
        [TestMethod]
        public void OtherNamespaceIsRefused()
        {
            Assert.IsTrue(LookupService.IsCrossNamespace(new V1SecretReference() { Name = "login", NamespaceProperty = "other-team" }, "seq"));
        }

    }

}
