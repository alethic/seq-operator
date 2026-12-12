using System;

using Alethic.Seq.Operator.RetentionPolicy;
using Alethic.Seq.Operator.Shared;
using Alethic.Seq.Operator.Signals;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Retention;
using Seq.Api.Model.Shared;
using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers how a Signal's and a RetentionPolicy's configuration are applied to what Seq has.
    /// </summary>
    [TestClass]
    public class SignalApplyTests
    {

        /// <summary>
        /// A signal as Seq might return it.
        /// </summary>
        static SignalEntity Existing() => new()
        {
            Id = "signal-1",
            Title = "Errors",
            Filters =
            [
                new DescriptiveFilterPart() { Filter = "@Level = 'Error'", Description = "Errors" },
                new DescriptiveFilterPart() { Filter = "Application = 'orders'", Description = "Orders", DescriptionIsExcluded = true },
            ],
            Columns = [new SignalColumnPart() { Expression = "Application" }, new SignalColumnPart() { Expression = "Environment" }],
        };

        /// <summary>
        /// Filters and columns as Seq has them change nothing.
        /// </summary>
        [TestMethod]
        public void ConfMatchingSeqChangesNothing()
        {
            var conf = new V1SignalConf()
            {
                Title = "Errors",
                Filters = [new V1DescriptiveFilter() { Filter = "@Level = 'Error'" }, new V1DescriptiveFilter() { Filter = "Application = 'orders'" }],
                Columns = [new V1SignalColumn() { Expression = "Application" }, new V1SignalColumn() { Expression = "Environment" }],
            };

            Assert.IsFalse(V1SignalController.ApplyToApi(Existing(), conf));
        }

        /// <summary>
        /// Filters and columns removed from the spec are removed from Seq.
        /// </summary>
        [TestMethod]
        public void ShorterListsReplaceSeqs()
        {
            var signal = Existing();
            var conf = new V1SignalConf()
            {
                Filters = [new V1DescriptiveFilter() { Filter = "Application = 'orders'" }],
                Columns = [],
            };

            Assert.IsTrue(V1SignalController.ApplyToApi(signal, conf));
            Assert.AreEqual(1, signal.Filters.Count);
            Assert.AreEqual("Application = 'orders'", signal.Filters[0].Filter);
            Assert.AreEqual(0, signal.Columns.Count);
        }

        /// <summary>
        /// A filter keeps the fields the spec leaves out from the filter Seq has with the same expression, wherever it
        /// moved in the list, and not from whichever filter happens to be in its position.
        /// </summary>
        [TestMethod]
        public void OmittedFilterFieldsFollowTheExpression()
        {
            var signal = Existing();
            var conf = new V1SignalConf()
            {
                Filters = [new V1DescriptiveFilter() { Filter = "Application = 'orders'" }, new V1DescriptiveFilter() { Filter = "@Level = 'Fatal'" }],
            };

            Assert.IsTrue(V1SignalController.ApplyToApi(signal, conf));
            Assert.AreEqual("Orders", signal.Filters[0].Description);
            Assert.IsTrue(signal.Filters[0].DescriptionIsExcluded);
            Assert.IsNull(signal.Filters[1].Description);
            Assert.IsFalse(signal.Filters[1].DescriptionIsExcluded);
        }

        /// <summary>
        /// A filter without an expression, which Seq fails on, is refused, as is a column without one.
        /// </summary>
        [TestMethod]
        public void FilterWithoutExpressionIsRefused()
        {
            Assert.IsNull(V1SignalController.Validate(new V1SignalConf() { Filters = [new V1DescriptiveFilter() { Filter = "A = 1" }] }));
            Assert.IsNotNull(V1SignalController.Validate(new V1SignalConf() { Filters = [new V1DescriptiveFilter() { FilterNonStrict = "Error" }] }));
            Assert.IsNotNull(V1SignalController.Validate(new V1SignalConf() { Columns = [new V1SignalColumn()] }));
        }

        /// <summary>
        /// A retention policy is only written when its retention time differs from Seq's.
        /// </summary>
        [TestMethod]
        public void RetentionPolicyIsOnlyWrittenWhenChanged()
        {
            var policy = new RetentionPolicyEntity() { RetentionTime = TimeSpan.FromDays(30) };
            Assert.IsFalse(V1RetentionPolicyController.ApplyToApi(policy, new V1RetentionPolicyConf() { RetentionTime = "30.00:00:00" }, null));
            Assert.IsFalse(V1RetentionPolicyController.ApplyToApi(policy, new V1RetentionPolicyConf(), null));
            Assert.IsTrue(V1RetentionPolicyController.ApplyToApi(policy, new V1RetentionPolicyConf() { RetentionTime = "7.00:00:00" }, null));
            Assert.AreEqual(TimeSpan.FromDays(7), policy.RetentionTime);
        }

        /// <summary>
        /// A retention policy's signal expression is applied when the conf sets it, left alone when it does not, and
        /// cleared by <c>{}</c>; its data source is applied when set.
        /// </summary>
        [TestMethod]
        public void RetentionPolicySignalExpressionAndDataSourceAreApplied()
        {
            var policy = new RetentionPolicyEntity() { RetentionTime = TimeSpan.FromDays(30), RemovedSignalExpression = SignalExpressionPart.Signal("signal-1") };

            Assert.IsFalse(V1RetentionPolicyController.ApplyToApi(policy, new V1RetentionPolicyConf() { RetentionTime = "30.00:00:00" }, null));
            Assert.AreEqual("signal-1", policy.RemovedSignalExpression?.ToString());

            var same = new V1RetentionPolicyConf() { RemovedSignalExpression = new() { SignalRef = new() { Name = "debug" } } };
            Assert.IsFalse(V1RetentionPolicyController.ApplyToApi(policy, same, SignalExpressionPart.Signal("signal-1")));

            var other = new V1RetentionPolicyConf() { RemovedSignalExpression = new() { SignalRef = new() { Id = "signal-2" } } };
            Assert.IsTrue(V1RetentionPolicyController.ApplyToApi(policy, other, SignalExpressionPart.Signal("signal-2")));
            Assert.AreEqual("signal-2", policy.RemovedSignalExpression?.ToString());

            Assert.IsTrue(V1RetentionPolicyController.ApplyToApi(policy, new V1RetentionPolicyConf() { RemovedSignalExpression = new(), DataSource = V1DataSource.Series }, null));
            Assert.IsNull(policy.RemovedSignalExpression);
            Assert.AreEqual(DataSource.Series, policy.DataSource);

            var info = V1RetentionPolicyController.ToInfo(policy);
            Assert.AreEqual(V1DataSource.Series, info.DataSource);
            Assert.IsNull(info.RemovedSignalExpression);
        }

        /// <summary>
        /// A retention policy's retention time must be a positive TimeSpan, its signal expression must be valid, and Seq
        /// takes a signal expression only for the stream.
        /// </summary>
        [TestMethod]
        public void RetentionPolicyConfIsValidated()
        {
            Assert.IsNull(new V1RetentionPolicyConf() { RetentionTime = "30.00:00:00", RemovedSignalExpression = new() { SignalRef = new() { Name = "debug" } } }.Validate());
            Assert.IsNull(new V1RetentionPolicyConf() { DataSource = V1DataSource.Series, RemovedSignalExpression = new() }.Validate());
            Assert.IsNotNull(new V1RetentionPolicyConf() { RetentionTime = "a month" }.Validate());
            Assert.IsNotNull(new V1RetentionPolicyConf() { RetentionTime = "00:00:00" }.Validate());
            Assert.IsNotNull(new V1RetentionPolicyConf() { RemovedSignalExpression = new() { SignalRef = new() } }.Validate());
            Assert.IsNotNull(new V1RetentionPolicyConf() { DataSource = V1DataSource.Series, RemovedSignalExpression = new() { SignalRef = new() { Id = "signal-1" } } }.Validate());
        }

        /// <summary>
        /// A signal's index suppression is written when the conf sets it and differs from Seq's.
        /// </summary>
        [TestMethod]
        public void SignalIndexSuppressionIsApplied()
        {
            var signal = Existing();
            Assert.IsFalse(V1SignalController.ApplyToApi(signal, new V1SignalConf() { IsIndexSuppressed = signal.IsIndexSuppressed }));
            Assert.IsTrue(V1SignalController.ApplyToApi(signal, new V1SignalConf() { IsIndexSuppressed = !signal.IsIndexSuppressed }));
            Assert.AreEqual(true, signal.IsIndexSuppressed);
        }

    }

}
