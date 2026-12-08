using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the validation of references to objects in Seq, by resource name or by ID.
    /// </summary>
    [TestClass]
    public class V1EntityReferenceTests
    {

        /// <summary>
        /// A reference by name, with or without a namespace, or by ID alone, is valid.
        /// </summary>
        [TestMethod]
        public void NameOrIdIsValid()
        {
            Assert.IsNull(new V1EntityReference { Name = "email" }.Validate("r"));
            Assert.IsNull(new V1EntityReference { Namespace = "ops", Name = "email" }.Validate("r"));
            Assert.IsNull(new V1EntityReference { Id = "appinstance-1" }.Validate("r"));
        }

        /// <summary>
        /// A reference giving neither or both of a name and an ID is rejected.
        /// </summary>
        [TestMethod]
        public void ExactlyOneOfNameAndId()
        {
            StringAssert.Contains(new V1EntityReference().Validate("r"), "exactly one of name and id");
            StringAssert.Contains(new V1EntityReference { Name = "email", Id = "appinstance-1" }.Validate("r"), "exactly one of name and id");
        }

        /// <summary>
        /// A namespace means nothing with an ID, and blank values are rejected.
        /// </summary>
        [TestMethod]
        public void NamespaceOnlyWithNameAndNothingBlank()
        {
            Assert.IsNotNull(new V1EntityReference { Namespace = "ops", Id = "appinstance-1" }.Validate("r"));
            Assert.IsNotNull(new V1EntityReference { Name = " " }.Validate("r"));
            Assert.IsNotNull(new V1EntityReference { Id = "" }.Validate("r"));
            Assert.IsNotNull(new V1EntityReference { Namespace = "", Name = "email" }.Validate("r"));
        }

        /// <summary>
        /// A reference shows as its ID, or as its namespace and name.
        /// </summary>
        [TestMethod]
        public void ToStringGivesIdOrName()
        {
            Assert.AreEqual("appinstance-1", new V1EntityReference { Id = "appinstance-1" }.ToString());
            Assert.AreEqual("ops/email", new V1EntityReference { Namespace = "ops", Name = "email" }.ToString());
        }

    }

}
