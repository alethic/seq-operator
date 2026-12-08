using System.Collections.Generic;

using Alethic.Seq.Operator.Alerts;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers which alert configurations pass validation and which are rejected.
    /// </summary>
    [TestClass]
    public class AlertConfTests
    {

        /// <summary>
        /// A conf that sets nothing passes validation.
        /// </summary>
        [TestMethod]
        public void EmptyConfIsValid()
        {
            Assert.IsNull(new V1AlertConf().Validate());
        }

        /// <summary>
        /// A conf setting the title, time spans, a signal expression mixing an ID and a reference, columns, a having
        /// clause and a channel with overrides passes validation.
        /// </summary>
        [TestMethod]
        public void FullConfIsValid()
        {
            var conf = new V1AlertConf
            {
                Title = "Errors",
                TimeGrouping = "5m",
                SuppressionTime = "24h",
                SignalExpression = new() { Intersection = [new() { SignalRef = new() { Id = "signal-m33302" } }, new() { SignalRef = new() { Name = "orders" } }] },
                GroupBy = [new() { Value = "Application" }],
                Select = [new() { Label = "count", Value = "count(*)" }],
                Having = "count > 10",
                NotificationChannels = [new() { AppInstanceRef = new() { Name = "email" }, IncludedContributingEventLimit = 5, AppSettingOverrides = [new() { Name = "To", Value = "ops@example.com" }] }],
            };

            Assert.IsNull(conf.Validate());
        }

        /// <summary>
        /// A time grouping that is not a duration, is zero or negative, or is written as a .NET time span or a bare
        /// number, is rejected.
        /// </summary>
        /// <param name="value">A time grouping that must be rejected.</param>
        [TestMethod]
        [DataRow("soon")]
        [DataRow("0s")]
        [DataRow("-1m")]
        [DataRow("00:01:00")]
        [DataRow("60")]
        public void TimeGroupingMustBeAPositiveDuration(string value)
        {
            Assert.IsNotNull(new V1AlertConf { TimeGrouping = value }.Validate());
        }

        /// <summary>
        /// A suppression time of zero passes validation, but a negative one, or one that is not a duration, such as a
        /// bare number, is rejected.
        /// </summary>
        [TestMethod]
        public void SuppressionTimeMayBeZeroButNotNegative()
        {
            Assert.IsNull(new V1AlertConf { SuppressionTime = "0s" }.Validate());
            Assert.IsNull(new V1AlertConf { SuppressionTime = "0" }.Validate());
            Assert.IsNotNull(new V1AlertConf { SuppressionTime = "-1m" }.Validate());
            Assert.IsNotNull(new V1AlertConf { SuppressionTime = "an hour" }.Validate());
            Assert.IsNotNull(new V1AlertConf { SuppressionTime = "60" }.Validate());
        }

        /// <summary>
        /// The conf's signal expression is validated with it: an empty one passes, but one setting both an ID and a
        /// reference, or an empty union, is rejected.
        /// </summary>
        [TestMethod]
        public void SignalExpressionIsValidated()
        {
            Assert.IsNull(new V1AlertConf { SignalExpression = new() }.Validate());
            Assert.IsNotNull(new V1AlertConf { SignalExpression = new() { SignalRef = new() { Name = "a" }, Union = [new() { SignalRef = new() { Id = "signal-1" } }] } }.Validate());
            Assert.IsNotNull(new V1AlertConf { SignalExpression = new() { Union = [] } }.Validate());
        }

        /// <summary>
        /// A select or group-by column with a label but no value is rejected.
        /// </summary>
        [TestMethod]
        public void ColumnsNeedAValue()
        {
            Assert.IsNotNull(new V1AlertConf { Select = [new() { Label = "count" }] }.Validate());
            Assert.IsNotNull(new V1AlertConf { GroupBy = [new() { Label = "app" }] }.Validate());
        }

        /// <summary>
        /// A notification channel is rejected when it names no app instance, names one by both ID and reference, gives
        /// an empty ID or a reference without a name, or sets a negative contributing event limit.
        /// </summary>
        [TestMethod]
        public void ChannelMustNameExactlyOneAppInstance()
        {
            Assert.IsNotNull(new V1AlertConf { NotificationChannels = [new()] }.Validate());
            Assert.IsNotNull(new V1AlertConf { NotificationChannels = [new() { AppInstanceRef = new() { Name = "email", Id = "appinstance-1" } }] }.Validate());
            Assert.IsNotNull(new V1AlertConf { NotificationChannels = [new() { AppInstanceRef = new() { Id = "" } }] }.Validate());
            Assert.IsNotNull(new V1AlertConf { NotificationChannels = [new() { AppInstanceRef = new() }] }.Validate());
            Assert.IsNotNull(new V1AlertConf { NotificationChannels = [new() { AppInstanceRef = new() { Id = "appinstance-1" }, IncludedContributingEventLimit = -1 }] }.Validate());
        }

        /// <summary>
        /// A channel's app setting overrides are validated with it, so an override without a value is rejected.
        /// </summary>
        [TestMethod]
        public void ChannelOverridesAreValidated()
        {
            Assert.IsNotNull(new V1AlertConf { NotificationChannels = [new() { AppInstanceRef = new() { Id = "appinstance-1" }, AppSettingOverrides = [new() { Name = "To" }] }] }.Validate());
        }

        /// <summary>
        /// Empty column, channel and notification property lists pass validation.
        /// </summary>
        [TestMethod]
        public void EmptyListsAreValid()
        {
            var conf = new V1AlertConf { GroupBy = [], Select = [], NotificationChannels = [], NotificationProperties = new Dictionary<string, System.Text.Json.Nodes.JsonNode?>() };
            Assert.IsNull(conf.Validate());
        }

    }

}
