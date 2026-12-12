using System.Linq;

using Alethic.Seq.Operator.Shared;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the validation of signal expressions, their conversion to Seq's form, and the Signals they reference.
    /// </summary>
    [TestClass]
    public class SignalExpressionTests
    {

        /// <summary>
        /// Resolves a Signal reference to an ID made from its name.
        /// </summary>
        static string IdOf(V1EntityReference reference) => "signal-" + reference.Name;

        /// <summary>
        /// An empty expression passes validation and converts to no expression at all.
        /// </summary>
        [TestMethod]
        public void EmptyMeansNoSignals()
        {
            var expression = new V1SignalExpression();
            Assert.IsNull(expression.Validate("e"));
            Assert.IsNull(expression.ToApi(IdOf));
        }

        /// <summary>
        /// A single Signal converts to its ID, whether the reference gives it or it is resolved from the name.
        /// </summary>
        [TestMethod]
        public void SingleSignalByIdOrReference()
        {
            Assert.AreEqual("signal-m33301", new V1SignalExpression { SignalRef = new() { Id = "signal-m33301" } }.ToApi(IdOf)!.SignalId);
            Assert.AreEqual("signal-orders", new V1SignalExpression { SignalRef = new() { Name = "orders" } }.ToApi(IdOf)!.SignalId);
        }

        /// <summary>
        /// An intersection containing a union passes validation and converts to an intersection whose right operand is
        /// that union, shown in status with ',' for intersection and '~' for union.
        /// </summary>
        [TestMethod]
        public void IntersectionOfUnions()
        {
            var expression = new V1SignalExpression
            {
                Intersection =
                [
                    new() { SignalRef = new() { Name = "errors" } },
                    new() { Union = [new() { SignalRef = new() { Name = "orders" } }, new() { SignalRef = new() { Id = "signal-payments" } }] },
                ],
            };

            Assert.IsNull(expression.Validate("e"));
            var part = expression.ToApi(IdOf)!;
            Assert.AreEqual(SignalExpressionKind.Intersection, part.Kind);
            Assert.AreEqual("signal-errors", part.Left.SignalId);
            Assert.AreEqual(SignalExpressionKind.Union, part.Right.Kind);
            Assert.AreEqual("signal-errors,(signal-orders~signal-payments)", SignalExpressions.ToInfo(part));
        }

        /// <summary>
        /// A union containing an intersection passes validation and converts to a union.
        /// </summary>
        [TestMethod]
        public void UnionOfIntersections()
        {
            var expression = new V1SignalExpression
            {
                Union =
                [
                    new() { Intersection = [new() { SignalRef = new() { Id = "a" } }, new() { SignalRef = new() { Id = "b" } }] },
                    new() { SignalRef = new() { Id = "c" } },
                ],
            };

            Assert.IsNull(expression.Validate("e"));
            Assert.AreEqual(SignalExpressionKind.Union, expression.ToApi(IdOf)!.Kind);
        }

        /// <summary>
        /// More than two operands are combined pairwise, keeping their order.
        /// </summary>
        [TestMethod]
        public void ManyOperandsAreCombinedInOrder()
        {
            var part = new V1SignalExpression { Intersection = [new() { SignalRef = new() { Id = "a" } }, new() { SignalRef = new() { Id = "b" } }, new() { SignalRef = new() { Id = "c" } }] }.ToApi(IdOf)!;
            Assert.AreEqual("a,b,c", SignalExpressions.ToInfo(part)!.Replace("(", "").Replace(")", ""));
        }

        /// <summary>
        /// Every signal reference in the expression is listed, however deep, with its namespace if it gives one, and
        /// signals given by ID too, so that they can be checked against ReferenceGrants.
        /// </summary>
        [TestMethod]
        public void ReferencesAreListed()
        {
            var expression = new V1SignalExpression
            {
                Intersection =
                [
                    new() { SignalRef = new() { Name = "errors" } },
                    new() { Union = [new() { SignalRef = new() { Name = "orders", Namespace = "shop" } }, new() { SignalRef = new() { Id = "signal-1" } }] },
                ],
            };

            CollectionAssert.AreEqual(new[] { "/errors", "shop/orders", "signal-1" }, expression.References().Select(i => i.Id ?? i.ToString()).ToArray());
        }

        /// <summary>
        /// An expression or operand is rejected that sets nothing, or more than one of a reference, a union and an
        /// intersection.
        /// </summary>
        [TestMethod]
        public void EachLevelSetsExactlyOneThing()
        {
            Assert.IsNotNull(new V1SignalExpression { SignalRef = new() { Name = "b" }, Union = [new() { SignalRef = new() { Name = "a" } }] }.Validate("e"));
            Assert.IsNotNull(new V1SignalExpression { Union = [new()] }.Validate("e"));
            Assert.IsNotNull(new V1SignalExpression { Union = [new() { Union = [new()] }] }.Validate("e"));
            Assert.IsNotNull(new V1SignalExpression { Union = [new() { SignalRef = new() { Id = "a" }, Intersection = [new() { SignalRef = new() { Id = "b" } }] }] }.Validate("e"));
        }

        /// <summary>
        /// An empty union or intersection, a blank ID, or a reference with neither a name nor an ID is rejected.
        /// </summary>
        [TestMethod]
        public void ListsAndNamesMayNotBeEmpty()
        {
            Assert.IsNotNull(new V1SignalExpression { Union = [] }.Validate("e"));
            Assert.IsNotNull(new V1SignalExpression { Intersection = [new() { Union = [] }] }.Validate("e"));
            Assert.IsNotNull(new V1SignalExpression { SignalRef = new() { Id = " " } }.Validate("e"));
            Assert.IsNotNull(new V1SignalExpression { SignalRef = new() }.Validate("e"));
        }

        /// <summary>
        /// A validation error gives the path of the operand at fault.
        /// </summary>
        [TestMethod]
        public void MessageSaysWhere()
        {
            StringAssert.Contains(new V1SignalExpression { Union = [new() { SignalRef = new() { Id = "a" } }, new()] }.Validate("signalExpression"), "signalExpression.union[1]");
        }

    }

}
