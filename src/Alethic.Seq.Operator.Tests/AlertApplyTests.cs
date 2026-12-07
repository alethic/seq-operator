using System;
using System.Collections.Generic;

using Alethic.Seq.Operator.Alerts;
using Alethic.Seq.Operator.Shared;

using LogEventLevel = Seq.Api.Model.LogEvents.LogEventLevel;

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
                new() { Id = "channel-1", NotificationAppInstanceId = "appinstance-1", NotificationMessage = "Errors!", IncludeContributingEvents = true, IncludedContributingEventLimit = 10, NotificationAppSettingOverrides = new() { ["To"] = "ops@example.com", ["Password"] = AppSettingValues.SeqPreserve } },
            ],
            SuppressionTime = TimeSpan.FromHours(1),
        };

        static ResolvedAppSettings Overrides(params (string Name, string? Value)[] values)
        {
            var dictionary = new Dictionary<string, string?>();
            foreach (var (name, value) in values)
                dictionary[name] = value;

            return new ResolvedAppSettings(dictionary, new HashSet<string>(), "hash");
        }

        static SignalExpression Signal(string id) => new() { Id = id };

        [TestMethod]
        public void EmptyConfChangesNothing()
        {
            var alert = Existing();
            Assert.IsFalse(V1AlertController.ApplyToApi(alert, new AlertConf(), null, null, false));
            Assert.AreEqual("signal-1", SignalExpressions.ToInfo(alert.SignalExpression));
            Assert.AreEqual(1, alert.NotificationChannels.Count);
        }

        [TestMethod]
        public void ConfMatchingSeqChangesNothing()
        {
            var conf = new AlertConf
            {
                Title = "Errors",
                Description = "Too many errors",
                SignalExpression = Signal("signal-1"),
                Where = "Application = 'orders'",
                GroupBy = [new() { Value = "Environment", Label = "env" }],
                TimeGrouping = "00:01:00",
                Select = [new() { Value = "count(*)", Label = "count" }],
                Having = "count > 0",
                NotificationLevel = Alethic.Seq.Operator.Shared.LogEventLevel.Warning,
                NotificationProperties = new Dictionary<string, string?> { ["Team"] = "payments" },
                NotificationChannels = [new() { AppInstanceId = "appinstance-1", Message = "Errors!", IncludeContributingEvents = true, IncludedContributingEventLimit = 10, AppSettingOverrides = [new() { Name = "To", Value = "ops@example.com" }, new() { Name = "Password", Value = "s3cret" }] }],
                SuppressionTime = "01:00:00",
            };

            // the password Seq does not return matches the one the spec gives, as long as it has not changed since it was sent
            var channels = new[] { new ResolvedNotificationChannel("appinstance-1", Overrides(("To", "ops@example.com"), ("Password", "s3cret"))) };
            Assert.IsFalse(V1AlertController.ApplyToApi(Existing(), conf, SignalExpressionPart.Signal("signal-1"), channels, false));
        }

        [TestMethod]
        public void ChangedOverridesAreSentAgain()
        {
            var alert = Existing();
            var conf = new AlertConf { NotificationChannels = [new() { AppInstanceId = "appinstance-1", AppSettingOverrides = [new() { Name = "To", Value = "ops@example.com" }, new() { Name = "Password", Value = "n3w" }] }] };
            var channels = new[] { new ResolvedNotificationChannel("appinstance-1", Overrides(("To", "ops@example.com"), ("Password", "n3w"))) };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, channels, true));
            Assert.AreEqual("n3w", alert.NotificationChannels[0].NotificationAppSettingOverrides["Password"]);
            Assert.AreEqual("channel-1", alert.NotificationChannels[0].Id);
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
                NotificationLevel = Alethic.Seq.Operator.Shared.LogEventLevel.Error,
            };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, null, false));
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
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, new AlertConf { Where = "" }, null, null, false));
            Assert.IsNull(alert.Where);
        }

        [TestMethod]
        public void SignalExpressionReplacesSeqs()
        {
            var alert = Existing();
            var expression = SignalExpressionPart.Union(SignalExpressionPart.Signal("signal-2"), SignalExpressionPart.Signal("signal-3"));
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, new AlertConf { SignalExpression = new() }, expression, null, false));
            Assert.AreEqual(SignalExpressionKind.Union, alert.SignalExpression.Kind);
        }

        [TestMethod]
        public void EmptySignalExpressionClearsIt()
        {
            var alert = Existing();
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, new AlertConf { SignalExpression = new() }, null, null, false));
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

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, null, false));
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
            var conf = new AlertConf { NotificationChannels = [new() { AppInstanceRef = new() { Name = "email" }, Message = "Orders are failing" }] };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, [new("appinstance-1", null)], false));
            var channel = alert.NotificationChannels[0];
            Assert.AreEqual("channel-1", channel.Id);
            Assert.AreEqual("Orders are failing", channel.NotificationMessage);
            Assert.IsTrue(channel.IncludeContributingEvents);
            Assert.AreEqual(10u, channel.IncludedContributingEventLimit);
            Assert.AreEqual("ops@example.com", channel.NotificationAppSettingOverrides["To"]);
            Assert.AreEqual(AppSettingValues.SeqPreserve, channel.NotificationAppSettingOverrides["Password"]);
        }

        [TestMethod]
        public void ChannelToAnotherAppStartsAfresh()
        {
            var alert = Existing();
            var conf = new AlertConf { NotificationChannels = [new() { AppInstanceId = "appinstance-2" }] };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, [new("appinstance-2", null)], false));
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
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, new AlertConf { NotificationChannels = [] }, null, [], false));
            Assert.AreEqual(0, alert.NotificationChannels.Count);
        }

        [TestMethod]
        public void ChannelsNeedResolvingEach()
        {
            var conf = new AlertConf { NotificationChannels = [new() { AppInstanceRef = new() { Name = "email" } }] };
            Assert.ThrowsExactly<ArgumentException>(() => V1AlertController.ApplyToApi(Existing(), conf, null, null, false));
        }

        [TestMethod]
        public void InfoRedactsOverridesFromSecretsAndCollapsesDuplicateProperties()
        {
            var alert = Existing();
            alert.NotificationProperties = [new EventPropertyPart("Team", "payments"), new EventPropertyPart("Team", "orders"), new EventPropertyPart("Count", 3L)];
            var channels = new List<AlertNotificationChannel> { new() { AppInstanceId = "appinstance-1", AppSettingOverrides = [new() { Name = "To", ValueFrom = new() { SecretKeyRef = new() { Name = "ops", Key = "to" } } }] } };

            var info = V1AlertController.ToInfo(alert, channels);
            Assert.AreEqual(2, info.NotificationProperties!.Count);
            Assert.AreEqual("payments", info.NotificationProperties["Team"]);
            Assert.AreEqual("3", info.NotificationProperties["Count"]);
            Assert.AreEqual("signal-1", info.SignalExpression);
            Assert.AreEqual("00:01:00", info.TimeGrouping);
            Assert.AreEqual("channel-1", info.NotificationChannels![0].Id);
            Assert.AreEqual(10L, info.NotificationChannels[0].IncludedContributingEventLimit);
            Assert.AreEqual(AppSettingValues.Redacted, info.NotificationChannels[0].AppSettingOverrides!["To"]);
            Assert.AreEqual(AppSettingValues.Redacted, info.NotificationChannels[0].AppSettingOverrides!["Password"]);
        }

    }

}
