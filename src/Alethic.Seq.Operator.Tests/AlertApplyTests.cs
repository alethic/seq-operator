using System;
using System.Collections.Generic;

using Alethic.Seq.Operator.Alerts;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Alerting;
using Seq.Api.Model.LogEvents;
using Seq.Api.Model.Shared;
using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.Tests
{

    [TestClass]
    public class AlertApplyTests
    {

        /// <summary>
        /// An alert as Seq might return it.
        /// </summary>
        /// <returns></returns>
        static AlertEntity Existing() => new()
        {
            Id = "alert-1",
            Title = "Errors",
            Description = "Too many errors",
            SignalExpression = SignalExpressionPart.Signal("signal-1"),
            Where = "Application = 'orders'",
            GroupBy = [new() { Value = "Environment", Label = "env" }],
            TimeGrouping = TimeSpan.FromMinutes(1),
            Select = [new() { Value = "count(*)", Label = "count" }],
            Having = "count > 0",
            NotificationLevel = LogEventLevel.Warning,
            NotificationProperties = [new EventPropertyPart("Team", "payments")],
            NotificationChannels =
            [
                new() { Id = "channel-1", NotificationAppInstanceId = "appinstance-1", NotificationMessage = "Errors!", IncludeContributingEvents = true, IncludedContributingEventLimit = 10, NotificationAppSettingOverrides = new() { ["To"] = "ops@example.com" } },
            ],
            SuppressionTime = TimeSpan.FromHours(1),
        };

        [TestMethod]
        public void EmptyConfChangesNothing()
        {
            var alert = Existing();
            Assert.IsFalse(V1AlertController.ApplyToApi(alert, new AlertConf(), null, null));
            Assert.AreEqual("signal-1", V1AlertController.ToInfo(alert.SignalExpression));
            Assert.AreEqual(1, alert.NotificationChannels.Count);
        }

        [TestMethod]
        public void ConfMatchingSeqChangesNothing()
        {
            var conf = new AlertConf
            {
                Title = "Errors",
                Description = "Too many errors",
                Signals = [new() { Id = "signal-1" }],
                Where = "Application = 'orders'",
                GroupBy = [new() { Value = "Environment", Label = "env" }],
                TimeGrouping = "00:01:00",
                Select = [new() { Value = "count(*)", Label = "count" }],
                Having = "count > 0",
                NotificationLevel = Shared.LogEventLevel.Warning,
                NotificationProperties = new Dictionary<string, string?> { ["Team"] = "payments" },
                NotificationChannels = [new() { AppInstanceId = "appinstance-1", Message = "Errors!", IncludeContributingEvents = true, IncludedContributingEventLimit = 10, AppSettingOverrides = new Dictionary<string, string?> { ["To"] = "ops@example.com" } }],
                SuppressionTime = "01:00:00",
            };

            Assert.IsFalse(V1AlertController.ApplyToApi(Existing(), conf, SignalExpressionPart.Signal("signal-1"), ["appinstance-1"]));
        }

        [TestMethod]
        public void ScalarsAreApplied()
        {
            var alert = Existing();
            var conf = new AlertConf
            {
                Title = "Fatal errors",
                IsProtected = true,
                IsDisabled = true,
                Having = "count > 5",
                TimeGrouping = "00:05:00",
                SuppressionTime = "1.00:00:00",
                NotificationLevel = Shared.LogEventLevel.Error,
            };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, null));
            Assert.AreEqual("Fatal errors", alert.Title);
            Assert.IsTrue(alert.IsProtected);
            Assert.IsTrue(alert.IsDisabled);
            Assert.AreEqual("count > 5", alert.Having);
            Assert.AreEqual(TimeSpan.FromMinutes(5), alert.TimeGrouping);
            Assert.AreEqual(TimeSpan.FromDays(1), alert.SuppressionTime);
            Assert.AreEqual(LogEventLevel.Error, alert.NotificationLevel);

            // left out of the conf, so left alone
            Assert.AreEqual("Too many errors", alert.Description);
            Assert.AreEqual("Application = 'orders'", alert.Where);
        }

        [TestMethod]
        public void EmptyWhereClearsIt()
        {
            var alert = Existing();
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, new AlertConf { Where = "" }, null, null));
            Assert.IsNull(alert.Where);
        }

        [TestMethod]
        public void SignalsAreIntersected()
        {
            var expression = V1AlertController.ToSignalExpression(["signal-1", "signal-2", "signal-3"]);
            Assert.AreEqual("signal-1,signal-2,signal-3", V1AlertController.ToInfo(expression)!.Replace("(", "").Replace(")", ""));
            Assert.AreEqual(SignalExpressionKind.Intersection, expression!.Kind);
            Assert.AreEqual(SignalExpressionKind.Signal, V1AlertController.ToSignalExpression(["signal-1"])!.Kind);
            Assert.IsNull(V1AlertController.ToSignalExpression([]));
        }

        [TestMethod]
        public void SignalsReplaceTheExpression()
        {
            var alert = Existing();
            var conf = new AlertConf { Signals = [new() { Id = "signal-2" }, new() { Id = "signal-3" }] };
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, V1AlertController.ToSignalExpression(["signal-2", "signal-3"]), null));
            Assert.AreEqual("signal-2,signal-3", V1AlertController.ToInfo(alert.SignalExpression));
        }

        [TestMethod]
        public void EmptySignalsClearTheExpression()
        {
            var alert = Existing();
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, new AlertConf { Signals = [] }, null, null));
            Assert.IsNull(alert.SignalExpression);
        }

        [TestMethod]
        public void ListsAreReplacedNotMerged()
        {
            var alert = Existing();
            var conf = new AlertConf
            {
                Select = [new() { Value = "count(*)", Label = "count" }, new() { Value = "max(Elapsed)", Label = "slowest" }],
                GroupBy = [],
                NotificationProperties = new Dictionary<string, string?> { ["Severity"] = "high" },
            };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, null));
            Assert.AreEqual(2, alert.Select.Count);
            Assert.AreEqual("slowest", alert.Select[1].Label);
            Assert.AreEqual(0, alert.GroupBy.Count);
            Assert.AreEqual(1, alert.NotificationProperties.Count);
            Assert.AreEqual("Severity", alert.NotificationProperties[0].Name);
        }

        [TestMethod]
        public void ChannelToTheSameAppKeepsItsIdAndUnsetFields()
        {
            var alert = Existing();
            var conf = new AlertConf { NotificationChannels = [new() { AppInstanceTitle = "Email", Message = "Orders are failing" }] };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, ["appinstance-1"]));
            var channel = alert.NotificationChannels[0];
            Assert.AreEqual("channel-1", channel.Id);
            Assert.AreEqual("Orders are failing", channel.NotificationMessage);
            Assert.IsTrue(channel.IncludeContributingEvents);
            Assert.AreEqual(10u, channel.IncludedContributingEventLimit);
            Assert.AreEqual("ops@example.com", channel.NotificationAppSettingOverrides["To"]);
        }

        [TestMethod]
        public void ChannelToAnotherAppStartsAfresh()
        {
            var alert = Existing();
            var conf = new AlertConf { NotificationChannels = [new() { AppInstanceId = "appinstance-2" }] };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, ["appinstance-2"]));
            var channel = alert.NotificationChannels[0];
            Assert.IsNull(channel.Id);
            Assert.AreEqual("appinstance-2", channel.NotificationAppInstanceId);
            Assert.IsNull(channel.NotificationMessage);
            Assert.IsFalse(channel.IncludeContributingEvents);
            Assert.AreEqual(0, channel.NotificationAppSettingOverrides.Count);
        }

        [TestMethod]
        public void ChannelsLeftOutOfTheListAreRemoved()
        {
            var alert = Existing();
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, new AlertConf { NotificationChannels = [] }, null, []));
            Assert.AreEqual(0, alert.NotificationChannels.Count);
        }

        [TestMethod]
        public void ChannelsNeedAnAppInstanceIdEach()
        {
            var conf = new AlertConf { NotificationChannels = [new() { AppInstanceTitle = "Email" }] };
            Assert.ThrowsExactly<ArgumentException>(() => V1AlertController.ApplyToApi(Existing(), conf, null, null));
        }

        [TestMethod]
        public void InfoCollapsesDuplicateNotificationProperties()
        {
            var alert = Existing();
            alert.NotificationProperties = [new EventPropertyPart("Team", "payments"), new EventPropertyPart("Team", "orders"), new EventPropertyPart("Count", 3L)];

            var info = V1AlertController.ToInfo(alert);
            Assert.AreEqual(2, info.NotificationProperties!.Count);
            Assert.AreEqual("payments", info.NotificationProperties["Team"]);
            Assert.AreEqual("3", info.NotificationProperties["Count"]);
            Assert.AreEqual("signal-1", info.SignalExpression);
            Assert.AreEqual("00:01:00", info.TimeGrouping);
            Assert.AreEqual("channel-1", info.NotificationChannels![0].Id);
            Assert.AreEqual(10L, info.NotificationChannels[0].IncludedContributingEventLimit);
        }

    }

}
