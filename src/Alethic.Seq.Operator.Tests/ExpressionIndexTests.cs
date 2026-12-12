using Alethic.Seq.Operator.ExpressionIndexes;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Indexing;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers when an expression index has to be replaced, since Seq cannot change one, and what replaces it.
    /// </summary>
    [TestClass]
    public class ExpressionIndexTests
    {

        /// <summary>
        /// An index as Seq might return it.
        /// </summary>
        static ExpressionIndexEntity Existing() => new() { Id = "expressionindex-1", Expression = "Application", Description = "Created by `admin`" };

        /// <summary>
        /// An index with the expression the conf gives is kept, whatever its description, while the conf leaves the
        /// description out.
        /// </summary>
        [TestMethod]
        public void SameExpressionIsKept()
        {
            Assert.IsFalse(V1ExpressionIndexController.NeedsReplacing(Existing(), new V1ExpressionIndexConf { Expression = "Application" }));
            Assert.IsFalse(V1ExpressionIndexController.NeedsReplacing(Existing(), new V1ExpressionIndexConf { Expression = "Application", Description = "Created by `admin`" }));
        }

        /// <summary>
        /// Another expression or description replaces the index; a description left out keeps the old one.
        /// </summary>
        [TestMethod]
        public void ChangeReplacesTheIndex()
        {
            var existing = Existing();
            var otherExpression = new V1ExpressionIndexConf { Expression = "Tenant" };
            Assert.IsTrue(V1ExpressionIndexController.NeedsReplacing(existing, otherExpression));
            var replacement = V1ExpressionIndexController.ToApi(otherExpression, existing);
            Assert.AreEqual("Tenant", replacement.Expression);
            Assert.AreEqual("Created by `admin`", replacement.Description);
            Assert.IsNull(replacement.Id);

            var otherDescription = new V1ExpressionIndexConf { Expression = "Application", Description = "By application" };
            Assert.IsTrue(V1ExpressionIndexController.NeedsReplacing(existing, otherDescription));
            Assert.AreEqual("By application", V1ExpressionIndexController.ToApi(otherDescription, existing).Description);
        }

        /// <summary>
        /// An index is created with the description the conf gives, or none, for Seq to fill in.
        /// </summary>
        [TestMethod]
        public void NewIndexTakesTheConf()
        {
            var index = V1ExpressionIndexController.ToApi(new V1ExpressionIndexConf { Expression = "ToLower(Tenant)" }, null);
            Assert.AreEqual("ToLower(Tenant)", index.Expression);
            Assert.IsNull(index.Description);
        }

        /// <summary>
        /// A conf without an expression is refused.
        /// </summary>
        [TestMethod]
        public void ExpressionIsRequired()
        {
            Assert.IsNull(new V1ExpressionIndexConf { Expression = "Application" }.Validate());
            Assert.IsNotNull(new V1ExpressionIndexConf { Description = "x" }.Validate());
            Assert.IsNotNull(new V1ExpressionIndexConf { Expression = " " }.Validate());
        }

        /// <summary>
        /// An index the resource asked Seq for without recording it is taken back when the resource asks for the same
        /// expression again, and never otherwise: not with no record, and not for another expression.
        /// </summary>
        [TestMethod]
        public void OnlyAnUnrecordedIndexIsTakenBack()
        {
            ExpressionIndexEntity[] indexes = [Existing(), new() { Id = "expressionindex-2", Expression = "Tenant" }];
            Assert.AreEqual("expressionindex-2", V1ExpressionIndexController.TakeBack(indexes, "Tenant", "Tenant")?.Id);
            Assert.IsNull(V1ExpressionIndexController.TakeBack(indexes, null, "Tenant"));
            Assert.IsNull(V1ExpressionIndexController.TakeBack(indexes, "Tenant", "Application"));
            Assert.IsNull(V1ExpressionIndexController.TakeBack(indexes, "Region", "Region"));
        }

    }

}
