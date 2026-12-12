using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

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

    /// <summary>
    /// Covers how an V1AlertConf is applied to an alert read from Seq, and how that alert is reported back as status
    /// info.
    /// </summary>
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

        /// <summary>
        /// Builds resolved app setting overrides holding the given names and values, none of them read from a Secret.
        /// </summary>
        static ResolvedAppSettings Overrides(params (string Name, string? Value)[] values)
        {
            var dictionary = new Dictionary<string, string?>();
            foreach (var (name, value) in values)
                dictionary[name] = value;

            return new ResolvedAppSettings(dictionary, new HashSet<string>(), "hash");
        }

        /// <summary>
        /// Builds a signal expression naming a single signal by ID.
        /// </summary>
        static V1SignalExpression Signal(string id) => new() { SignalRef = new() { Id = id } };

        /// <summary>
        /// An empty conf reports no change, and leaves the alert's signal expression and notification channels as Seq
        /// has them.
        /// </summary>
        [TestMethod]
        public void EmptyConfChangesNothing()
        {
            var alert = Existing();
            Assert.IsFalse(V1AlertController.ApplyToApi(alert, new V1AlertConf(), null, null, false));
            Assert.AreEqual("signal-1", SignalExpressions.ToInfo(alert.SignalExpression));
            Assert.AreEqual(1, alert.NotificationChannels.Count);
        }

        /// <summary>
        /// A conf giving every field the value Seq already has reports no change, including an override Seq does not
        /// return, as long as the overrides have not changed since they were last sent.
        /// </summary>
        [TestMethod]
        public void ConfMatchingSeqChangesNothing()
        {
            var conf = new V1AlertConf
            {
                Title = "Errors",
                Description = "Too many errors",
                SignalExpression = Signal("signal-1"),
                Where = "Application = 'orders'",
                GroupBy = [new() { Value = "Environment", Label = "env" }],
                TimeGrouping = "1m",
                Select = [new() { Value = "count(*)", Label = "count" }],
                Having = "count > 0",
                NotificationLevel = Alethic.Seq.Operator.Shared.V1LogEventLevel.Warning,
                NotificationProperties = new Dictionary<string, JsonNode?> { ["Team"] = "payments" },
                NotificationChannels = [new() { AppInstanceRef = new() { Id = "appinstance-1" }, Message = "Errors!", IncludeContributingEvents = true, IncludedContributingEventLimit = 10, AppSettingOverrides = [new() { Name = "To", Value = "ops@example.com" }, new() { Name = "Password", Value = "s3cret" }] }],
                SuppressionTime = "1h",
            };

            // the password Seq does not return matches the one the spec gives, as long as it has not changed since it was sent
            var channels = new[] { new ResolvedNotificationChannel("appinstance-1", Overrides(("To", "ops@example.com"), ("Password", "s3cret"))) };
            Assert.IsFalse(V1AlertController.ApplyToApi(Existing(), conf, SignalExpressionPart.Signal("signal-1"), channels, false));
        }

        /// <summary>
        /// When the overrides have changed since they were last sent, the channel is rewritten with the new values,
        /// including one Seq does not return, and keeps its ID.
        /// </summary>
        [TestMethod]
        public void ChangedOverridesAreSentAgain()
        {
            var alert = Existing();
            var conf = new V1AlertConf { NotificationChannels = [new() { AppInstanceRef = new() { Id = "appinstance-1" }, AppSettingOverrides = [new() { Name = "To", Value = "ops@example.com" }, new() { Name = "Password", Value = "n3w" }] }] };
            var channels = new[] { new ResolvedNotificationChannel("appinstance-1", Overrides(("To", "ops@example.com"), ("Password", "n3w"))) };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, channels, true));
            Assert.AreEqual("n3w", alert.NotificationChannels[0].NotificationAppSettingOverrides["Password"]);
            Assert.AreEqual("channel-1", alert.NotificationChannels[0].Id);
        }

        /// <summary>
        /// The scalar fields the conf sets are applied, with its time spans parsed and its notification level mapped to
        /// Seq's, and the fields it leaves out keep Seq's values.
        /// </summary>
        [TestMethod]
        public void ScalarsAreApplied()
        {
            var alert = Existing();
            var conf = new V1AlertConf
            {
                Title = "Fatal errors",
                Protected = true,
                Disabled = true,
                Having = "count > 5",
                TimeGrouping = "5m",
                SuppressionTime = "24h",
                NotificationLevel = Alethic.Seq.Operator.Shared.V1LogEventLevel.Error,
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

        /// <summary>
        /// Seq trims the where and having clauses and the group by and select columns, so padded ones that otherwise
        /// match what Seq has change nothing, and a where clause of only whitespace clears Seq's.
        /// </summary>
        [TestMethod]
        public void PaddedExpressionsMatchSeqsTrimmedOnes()
        {
            var alert = Existing();
            var conf = new V1AlertConf
            {
                Where = "  Application = 'orders' ",
                GroupBy = [new() { Value = " Environment ", Label = "env " }],
                Select = [new() { Value = " count(*)", Label = "count  " }],
                Having = "count > 0\n",
            };

            Assert.IsFalse(V1AlertController.ApplyToApi(alert, conf, null, null, false));

            conf.Where = "   ";
            conf.Having = " count > 1 ";
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, null, false));
            Assert.IsNull(alert.Where);
            Assert.AreEqual("count > 1", alert.Having);
        }

        /// <summary>
        /// An empty where clause clears the one Seq has, and is reported as a change.
        /// </summary>
        [TestMethod]
        public void EmptyWhereClearsIt()
        {
            var alert = Existing();
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, new V1AlertConf { Where = "" }, null, null, false));
            Assert.IsNull(alert.Where);
        }

        /// <summary>
        /// A signal expression in the conf replaces Seq's with the resolved expression, here a union of two signals.
        /// </summary>
        [TestMethod]
        public void SignalExpressionReplacesSeqs()
        {
            var alert = Existing();
            var expression = SignalExpressionPart.Union(SignalExpressionPart.Signal("signal-2"), SignalExpressionPart.Signal("signal-3"));
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, new V1AlertConf { SignalExpression = new() }, expression, null, false));
            Assert.AreEqual(SignalExpressionKind.Union, alert.SignalExpression.Kind);
        }

        /// <summary>
        /// An empty signal expression, which resolves to nothing, clears the one Seq has.
        /// </summary>
        [TestMethod]
        public void EmptySignalExpressionClearsIt()
        {
            var alert = Existing();
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, new V1AlertConf { SignalExpression = new() }, null, null, false));
            Assert.IsNull(alert.SignalExpression);
        }

        /// <summary>
        /// Select columns, group-by columns and notification properties replace Seq's lists outright, so entries the
        /// conf leaves out are dropped.
        /// </summary>
        [TestMethod]
        public void ListsAreReplacedNotMerged()
        {
            var alert = Existing();
            var conf = new V1AlertConf
            {
                Select = [new() { Value = "count(*)", Label = "count" }, new() { Value = "max(Elapsed)", Label = "slowest" }],
                GroupBy = [],
                NotificationProperties = new Dictionary<string, JsonNode?> { ["Severity"] = "high", ["Level"] = 3, ["Pager"] = new JsonObject { ["Escalate"] = true } },
            };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, null, false));
            Assert.AreEqual(2, alert.Select.Count);
            Assert.AreEqual("slowest", alert.Select[1].Label);
            Assert.AreEqual(0, alert.GroupBy.Count);
            Assert.AreEqual(3, alert.NotificationProperties.Count);
            Assert.AreEqual("Severity", alert.NotificationProperties[0].Name);
            Assert.AreEqual("{\"Escalate\":true}", Newtonsoft.Json.JsonConvert.SerializeObject(alert.NotificationProperties[2].Value));
        }

        /// <summary>
        /// A channel to the app instance the existing channel sends to keeps that channel's ID, and the fields and
        /// overrides the conf leaves out keep their values, including an override Seq does not return.
        /// </summary>
        [TestMethod]
        public void ChannelToTheSameAppKeepsItsIdAndUnsetFields()
        {
            var alert = Existing();
            var conf = new V1AlertConf { NotificationChannels = [new() { AppInstanceRef = new() { Name = "email" }, Message = "Orders are failing" }] };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, [new("appinstance-1", null)], false));
            var channel = alert.NotificationChannels[0];
            Assert.AreEqual("channel-1", channel.Id);
            Assert.AreEqual("Orders are failing", channel.NotificationMessage);
            Assert.IsTrue(channel.IncludeContributingEvents);
            Assert.AreEqual(10u, channel.IncludedContributingEventLimit);
            Assert.AreEqual("ops@example.com", channel.NotificationAppSettingOverrides["To"]);
            Assert.AreEqual(AppSettingValues.SeqPreserve, channel.NotificationAppSettingOverrides["Password"]);
        }

        /// <summary>
        /// A channel inserted ahead of an existing one does not take its place: the existing channel, now second, keeps
        /// its ID, message, options and overrides, and the new one starts afresh.
        /// </summary>
        [TestMethod]
        public void InsertedChannelLeavesTheOthersAsTheyWere()
        {
            var alert = Existing();
            var conf = new V1AlertConf { NotificationChannels = [new() { AppInstanceRef = new() { Id = "appinstance-2" } }, new() { AppInstanceRef = new() { Name = "email" } }] };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, [new("appinstance-2", null), new("appinstance-1", null)], false));
            Assert.AreEqual(2, alert.NotificationChannels.Count);
            Assert.IsNull(alert.NotificationChannels[0].Id);
            Assert.AreEqual("appinstance-2", alert.NotificationChannels[0].NotificationAppInstanceId);

            var kept = alert.NotificationChannels[1];
            Assert.AreEqual("channel-1", kept.Id);
            Assert.AreEqual("Errors!", kept.NotificationMessage);
            Assert.IsTrue(kept.IncludeContributingEvents);
            Assert.AreEqual(10u, kept.IncludedContributingEventLimit);
            Assert.AreEqual(AppSettingValues.SeqPreserve, kept.NotificationAppSettingOverrides["Password"]);
        }

        /// <summary>
        /// Channels are matched to Seq's by app instance: the one in the same position when it matches, else the first
        /// one not already taken, so two channels to one app instance each keep their own.
        /// </summary>
        [TestMethod]
        public void ChannelsAreMatchedByAppInstance()
        {
            var a1 = new NotificationChannelPart { Id = "c1", NotificationAppInstanceId = "a" };
            var b = new NotificationChannelPart { Id = "c2", NotificationAppInstanceId = "b" };
            var a2 = new NotificationChannelPart { Id = "c3", NotificationAppInstanceId = "a" };

            var matched = V1AlertController.MatchChannels([a1, b, a2], ["b", "a", "a", "c"]);
            Assert.AreSame(b, matched[0]);
            Assert.AreSame(a1, matched[1]);
            Assert.AreSame(a2, matched[2]);
            Assert.IsNull(matched[3]);

            matched = V1AlertController.MatchChannels([a1, b, a2], ["a", "x", "a"]);
            Assert.AreSame(a1, matched[0]);
            Assert.IsNull(matched[1]);
            Assert.AreSame(a2, matched[2]);
        }

        /// <summary>
        /// A channel to a different app instance replaces the existing one with a new channel, with no ID and none of
        /// the old channel's message, options or overrides.
        /// </summary>
        [TestMethod]
        public void ChannelToAnotherAppStartsAfresh()
        {
            var alert = Existing();
            var conf = new V1AlertConf { NotificationChannels = [new() { AppInstanceRef = new() { Id = "appinstance-2" } }] };

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, [new("appinstance-2", null)], false));
            var channel = alert.NotificationChannels[0];
            Assert.IsNull(channel.Id);
            Assert.AreEqual("appinstance-2", channel.NotificationAppInstanceId);
            Assert.IsNull(channel.NotificationMessage);
            Assert.IsFalse(channel.IncludeContributingEvents);
            Assert.AreEqual(0, channel.NotificationAppSettingOverrides.Count);
        }

        /// <summary>
        /// An empty channel list removes every channel Seq has.
        /// </summary>
        [TestMethod]
        public void ChannelsLeftOutOfTheListAreRemoved()
        {
            var alert = Existing();
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, new V1AlertConf { NotificationChannels = [] }, null, [], false));
            Assert.AreEqual(0, alert.NotificationChannels.Count);
        }

        /// <summary>
        /// Applying a conf that sets channels without passing them resolved throws ArgumentException.
        /// </summary>
        [TestMethod]
        public void ChannelsNeedResolvingEach()
        {
            var conf = new V1AlertConf { NotificationChannels = [new() { AppInstanceRef = new() { Name = "email" } }] };
            Assert.ThrowsExactly<ArgumentException>(() => V1AlertController.ApplyToApi(Existing(), conf, null, null, false));
        }

        /// <summary>
        /// Status info keeps only the first value of a repeated notification property and keeps each value's JSON type,
        /// renders the signal expression and time grouping, and redacts overrides read from a Secret and those Seq does
        /// not return.
        /// </summary>
        [TestMethod]
        public void InfoRedactsOverridesFromSecretsAndCollapsesDuplicateProperties()
        {
            var alert = Existing();
            alert.NotificationProperties = [new EventPropertyPart("Team", "payments"), new EventPropertyPart("Team", "orders"), new EventPropertyPart("Count", 3L)];
            var channels = new List<V1AlertNotificationChannel> { new() { AppInstanceRef = new() { Id = "appinstance-1" }, AppSettingOverrides = [new() { Name = "To", ValueFrom = new() { SecretKeyRef = new() { Name = "ops", Key = "to" } } }] } };

            var info = V1AlertController.ToInfo(alert, channels);
            Assert.AreEqual(2, info.NotificationProperties!.Count);
            Assert.AreEqual("\"payments\"", info.NotificationProperties["Team"]!.ToJsonString());
            Assert.AreEqual("3", info.NotificationProperties["Count"]!.ToJsonString());
            Assert.AreEqual("signal-1", info.SignalExpression);
            Assert.AreEqual("1m0s", info.TimeGrouping);
            Assert.AreEqual("channel-1", info.NotificationChannels![0].Id);
            Assert.AreEqual(10L, info.NotificationChannels[0].IncludedContributingEventLimit);
            Assert.AreEqual(AppSettingValues.Redacted, info.NotificationChannels[0].AppSettingOverrides!["To"]);
            Assert.AreEqual(AppSettingValues.Redacted, info.NotificationChannels[0].AppSettingOverrides!["Password"]);
        }

        /// <summary>
        /// Status shows an override's value only where some configured channel gives that plain value, wherever that
        /// channel sits in the list, so an override Seq still holds from a Secret stays hidden after the channels are
        /// reordered or the override is removed from the spec.
        /// </summary>
        [TestMethod]
        public void InfoShowsOnlyOverridesTheSpecGivesAsPlainValues()
        {
            var alert = Existing();
            alert.NotificationChannels[0].NotificationAppSettingOverrides = new() { ["To"] = "ops@example.com", ["WebhookUrl"] = "https://hooks.example.com/s3cret" };

            // the channel that gives To is second in the spec, and WebhookUrl is no longer given
            var channels = new List<V1AlertNotificationChannel>
            {
                new() { AppInstanceRef = new() { Id = "appinstance-2" } },
                new() { AppInstanceRef = new() { Id = "appinstance-1" }, AppSettingOverrides = [new() { Name = "To", Value = "ops@example.com" }] },
            };

            var overrides = V1AlertController.ToInfo(alert, channels).NotificationChannels![0].AppSettingOverrides!;
            Assert.AreEqual("ops@example.com", overrides["To"]);
            Assert.AreEqual(AppSettingValues.Redacted, overrides["WebhookUrl"]);
            Assert.AreEqual(AppSettingValues.Redacted, V1AlertController.ToInfo(alert, null).NotificationChannels![0].AppSettingOverrides!["To"]);
        }

        /// <summary>
        /// An alert's data source and joins are applied when the conf sets them, an unchanged set is no change, an empty
        /// list clears the joins, and status shows them.
        /// </summary>
        [TestMethod]
        public void DataSourceAndJoinsAreApplied()
        {
            var alert = Existing();
            var conf = new V1AlertConf() { DataSource = V1DataSource.Series, Joins = [new V1Join() { SetFunctionCall = " unnest(@Resource) ", Alias = "r" }] };
            Assert.IsTrue(V1AlertController.ApplyToApi(alert, conf, null, null, false));
            Assert.AreEqual(DataSource.Series, alert.DataSource);
            Assert.AreEqual(JoinKind.Lateral, alert.Joins[0].Kind);
            Assert.AreEqual("unnest(@Resource)", alert.Joins[0].SetFunctionCall);
            Assert.IsFalse(V1AlertController.ApplyToApi(alert, conf, null, null, false));

            var info = V1AlertController.ToInfo(alert, null);
            Assert.AreEqual(V1DataSource.Series, info.DataSource);
            Assert.AreEqual("r", info.Joins![0].Alias);

            Assert.IsTrue(V1AlertController.ApplyToApi(alert, new V1AlertConf() { Joins = [] }, null, null, false));
            Assert.AreEqual(0, alert.Joins.Count);
            Assert.AreEqual(DataSource.Series, alert.DataSource);
        }

        /// <summary>
        /// An alert Seq read back without the data source or joins the conf sets, as a Seq version without them returns
        /// it, did not keep them; one with them, or a conf that sets neither, did.
        /// </summary>
        [TestMethod]
        public void DroppedDataSourceAndJoinsAreDetected()
        {
            var conf = new V1AlertConf() { DataSource = V1DataSource.Series, Joins = [new V1Join() { SetFunctionCall = "unnest(@Resource)", Alias = "r" }] };
            var applied = Existing();
            V1AlertController.ApplyToApi(applied, conf, null, null, false);
            Assert.IsTrue(V1AlertController.KeepsDataSourceAndJoins(applied, conf));

            Assert.IsFalse(V1AlertController.KeepsDataSourceAndJoins(Existing(), conf));
            Assert.IsFalse(V1AlertController.KeepsDataSourceAndJoins(Existing(), new V1AlertConf() { DataSource = V1DataSource.Series }));
            Assert.IsTrue(V1AlertController.KeepsDataSourceAndJoins(Existing(), new V1AlertConf()));
        }

        /// <summary>
        /// A join without a set function call or an alias is refused.
        /// </summary>
        [TestMethod]
        public void IncompleteJoinIsRefused()
        {
            Assert.IsNull(new V1AlertConf() { Joins = [new V1Join() { SetFunctionCall = "unnest(@Resource)", Alias = "r" }] }.Validate());
            Assert.IsNotNull(new V1AlertConf() { Joins = [new V1Join() { Alias = "r" }] }.Validate());
            Assert.IsNotNull(new V1AlertConf() { Joins = [new V1Join() { SetFunctionCall = "unnest(@Resource)" }] }.Validate());
        }

    }

}
