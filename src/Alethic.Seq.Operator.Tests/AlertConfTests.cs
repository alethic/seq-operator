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
                SignalExpression = new() { Intersection = [new() { Id = "signal-m33302" }, new() { SignalRef = new() { Name = "orders" } }] },
                GroupBy = [new() { Value = "Application" }],
                Select = [new() { Label = "count", Value = "count(*)" }],
                Having = "count > 10",
                NotificationChannels = [new() { AppInstanceRef = new() { Name = "email" }, IncludedContributingEventLimit = 5, AppSettingOverrides = [new() { Name = "To", Value = "ops@example.com" }] }],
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
        public void SignalExpressionIsValidated()
        {
            Assert.IsNull(new AlertConf { SignalExpression = new() }.Validate());
            Assert.IsNotNull(new AlertConf { SignalExpression = new() { Id = "signal-1", SignalRef = new() { Name = "a" } } }.Validate());
            Assert.IsNotNull(new AlertConf { SignalExpression = new() { Union = [] } }.Validate());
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
            Assert.IsNotNull(new AlertConf { NotificationChannels = [new() { AppInstanceId = "appinstance-1", AppInstanceRef = new() { Name = "email" } }] }.Validate());
            Assert.IsNotNull(new AlertConf { NotificationChannels = [new() { AppInstanceId = "" }] }.Validate());
            Assert.IsNotNull(new AlertConf { NotificationChannels = [new() { AppInstanceRef = new() }] }.Validate());
            Assert.IsNotNull(new AlertConf { NotificationChannels = [new() { AppInstanceId = "appinstance-1", IncludedContributingEventLimit = -1 }] }.Validate());
        }

        [TestMethod]
        public void ChannelOverridesAreValidated()
        {
            Assert.IsNotNull(new AlertConf { NotificationChannels = [new() { AppInstanceId = "appinstance-1", AppSettingOverrides = [new() { Name = "To" }] }] }.Validate());
        }

        [TestMethod]
        public void EmptyListsAreValid()
        {
            var conf = new AlertConf { GroupBy = [], Select = [], NotificationChannels = [], NotificationProperties = new Dictionary<string, string?>() };
            Assert.IsNull(conf.Validate());
        }

    }

}
