using System.Linq;

using Alethic.Seq.Operator.Shared;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.Tests
{

    [TestClass]
    public class SignalExpressionTests
    {

        static string IdOf(V1EntityReference reference) => "signal-" + reference.Name;

        [TestMethod]
        public void EmptyMeansNoSignals()
        {
            var expression = new SignalExpression();
            Assert.IsNull(expression.Validate("e"));
            Assert.IsNull(expression.ToApi(IdOf));
        }

        [TestMethod]
        public void SingleSignalByIdOrReference()
        {
            Assert.AreEqual("signal-m33301", new SignalExpression { Id = "signal-m33301" }.ToApi(IdOf)!.SignalId);
            Assert.AreEqual("signal-orders", new SignalExpression { SignalRef = new() { Name = "orders" } }.ToApi(IdOf)!.SignalId);
        }

        [TestMethod]
        public void IntersectionOfUnions()
        {
            var expression = new SignalExpression
            {
                Intersection =
                [
                    new() { SignalRef = new() { Name = "errors" } },
                    new() { Union = [new() { SignalRef = new() { Name = "orders" } }, new() { Id = "signal-payments" }] },
                ],
            };

            Assert.IsNull(expression.Validate("e"));
            var part = expression.ToApi(IdOf)!;
            Assert.AreEqual(SignalExpressionKind.Intersection, part.Kind);
            Assert.AreEqual("signal-errors", part.Left.SignalId);
            Assert.AreEqual(SignalExpressionKind.Union, part.Right.Kind);
            Assert.AreEqual("signal-errors,(signal-orders~signal-payments)", SignalExpressions.ToInfo(part));
        }

        [TestMethod]
        public void UnionOfIntersections()
        {
            var expression = new SignalExpression
            {
                Union =
                [
                    new() { Intersection = [new() { Id = "a" }, new() { Id = "b" }] },
                    new() { Id = "c" },
                ],
            };

            Assert.IsNull(expression.Validate("e"));
            Assert.AreEqual(SignalExpressionKind.Union, expression.ToApi(IdOf)!.Kind);
        }

        [TestMethod]
        public void ManyOperandsAreCombinedInOrder()
        {
            var part = new SignalExpression { Intersection = [new() { Id = "a" }, new() { Id = "b" }, new() { Id = "c" }] }.ToApi(IdOf)!;
            Assert.AreEqual("a,b,c", SignalExpressions.ToInfo(part)!.Replace("(", "").Replace(")", ""));
        }

        [TestMethod]
        public void ReferencesAreListed()
        {
            var expression = new SignalExpression
            {
                Intersection =
                [
                    new() { SignalRef = new() { Name = "errors" } },
                    new() { Union = [new() { SignalRef = new() { Name = "orders", Namespace = "shop" } }, new() { Id = "signal-1" }] },
                ],
            };

            CollectionAssert.AreEqual(new[] { "/errors", "shop/orders" }, expression.References().Select(i => i.ToString()).ToArray());
        }

        [TestMethod]
        public void EachLevelSetsExactlyOneThing()
        {
            Assert.IsNotNull(new SignalExpression { Id = "a", SignalRef = new() { Name = "b" } }.Validate("e"));
            Assert.IsNotNull(new SignalExpression { Union = [new()] }.Validate("e"));
            Assert.IsNotNull(new SignalExpression { Union = [new() { Union = [new()] }] }.Validate("e"));
            Assert.IsNotNull(new SignalExpression { Union = [new() { Id = "a", Intersection = [new() { Id = "b" }] }] }.Validate("e"));
        }

        [TestMethod]
        public void ListsAndNamesMayNotBeEmpty()
        {
            Assert.IsNotNull(new SignalExpression { Union = [] }.Validate("e"));
            Assert.IsNotNull(new SignalExpression { Intersection = [new() { Union = [] }] }.Validate("e"));
            Assert.IsNotNull(new SignalExpression { Id = " " }.Validate("e"));
            Assert.IsNotNull(new SignalExpression { SignalRef = new() }.Validate("e"));
        }

        [TestMethod]
        public void MessageSaysWhere()
        {
            StringAssert.Contains(new SignalExpression { Union = [new() { Id = "a" }, new()] }.Validate("signalExpression"), "signalExpression.union[1]");
        }

    }

}
