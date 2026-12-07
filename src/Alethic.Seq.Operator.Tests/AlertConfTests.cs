using System.Collections.Generic;

using Alethic.Seq.Operator.Alerts;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    [TestClass]
    public class AlertConfTests
    {

        [TestMethod]
        public void EmptyConfIsValid()
        {
            Assert.IsNull(new AlertConf().Validate());
        }

        [TestMethod]
        public void FullConfIsValid()
        {
            var conf = new AlertConf
            {
                Title = "Errors",
                TimeGrouping = "00:05:00",
                SuppressionTime = "1.00:00:00",
                Signals = [new() { Id = "signal-m33302" }, new() { SignalRef = new() { Name = "orders" } }],
                GroupBy = [new() { Value = "Application" }],
                Select = [new() { Label = "count", Value = "count(*)" }],
                Having = "count > 10",
                NotificationChannels = [new() { AppInstanceTitle = "Email", IncludedContributingEventLimit = 5 }],
            };

            Assert.IsNull(conf.Validate());
        }

        [TestMethod]
        [DataRow("soon")]
        [DataRow("00:00:00")]
        [DataRow("-00:01:00")]
        public void TimeGroupingMustBeAPositiveTimeSpan(string value)
        {
            Assert.IsNotNull(new AlertConf { TimeGrouping = value }.Validate());
        }

        [TestMethod]
        public void SuppressionTimeMayBeZeroButNotNegative()
        {
            Assert.IsNull(new AlertConf { SuppressionTime = "00:00:00" }.Validate());
            Assert.IsNotNull(new AlertConf { SuppressionTime = "-00:01:00" }.Validate());
            Assert.IsNotNull(new AlertConf { SuppressionTime = "an hour" }.Validate());
        }

        [TestMethod]
        public void SignalMustSetExactlyOneOfIdAndSignalRef()
        {
            Assert.IsNotNull(new AlertConf { Signals = [new()] }.Validate());
            Assert.IsNotNull(new AlertConf { Signals = [new() { Id = "signal-1", SignalRef = new() { Name = "a" } }] }.Validate());
            Assert.IsNotNull(new AlertConf { Signals = [new() { Id = " " }] }.Validate());
            Assert.IsNotNull(new AlertConf { Signals = [new() { SignalRef = new() }] }.Validate());
        }

        [TestMethod]
        public void ColumnsNeedAValue()
        {
            Assert.IsNotNull(new AlertConf { Select = [new() { Label = "count" }] }.Validate());
            Assert.IsNotNull(new AlertConf { GroupBy = [new() { Label = "app" }] }.Validate());
        }

        [TestMethod]
        public void ChannelMustNameExactlyOneAppInstance()
        {
            Assert.IsNotNull(new AlertConf { NotificationChannels = [new()] }.Validate());
            Assert.IsNotNull(new AlertConf { NotificationChannels = [new() { AppInstanceId = "appinstance-1", AppInstanceTitle = "Email" }] }.Validate());
            Assert.IsNotNull(new AlertConf { NotificationChannels = [new() { AppInstanceTitle = "" }] }.Validate());
            Assert.IsNotNull(new AlertConf { NotificationChannels = [new() { AppInstanceId = "appinstance-1", IncludedContributingEventLimit = -1 }] }.Validate());
        }

        [TestMethod]
        public void EmptyListsAreValid()
        {
            var conf = new AlertConf { Signals = [], GroupBy = [], Select = [], NotificationChannels = [], NotificationProperties = new Dictionary<string, string?>() };
            Assert.IsNull(conf.Validate());
        }

    }

}
