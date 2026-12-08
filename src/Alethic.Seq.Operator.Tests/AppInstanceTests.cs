using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

using Alethic.Seq.Operator.AppInstances;
using Alethic.Seq.Operator.Shared;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.AppInstances;
using Seq.Api.Model.Inputs;
using Seq.Api.Model.Shared;
using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers how an V1AppInstanceConf is applied to an app instance read from Seq, how that app instance is reported as
    /// status info, and how the conf is validated.
    /// </summary>
    [TestClass]
    public class AppInstanceTests
    {

        /// <summary>
        /// An app instance as Seq might return it.
        /// </summary>
        /// <returns></returns>
        static AppInstanceEntity Existing() => new()
        {
            Id = "appinstance-1",
            AppId = "hostedapp-1",
            Title = "Ops email",
            Settings = new() { ["To"] = "ops@example.com", ["Host"] = "smtp.example.com", ["Password"] = AppSettingValues.SeqPreserve, ["Port"] = "" },
            InvocationOverridableSettings = ["To"],
            AcceptDirectInvocation = true,
            AcceptPrivilegedInvocation = true,
            AcceptStreamedEvents = false,
            SuppressionTime = TimeSpan.Zero,
            EventsPerSuppressionWindow = 1,
            InputSettings = new InputSettingsPart(),
        };

        /// <summary>
        /// Builds resolved settings holding the given names and values, none of them read from a Secret.
        /// </summary>
        static ResolvedAppSettings Settings(params (string Name, string? Value)[] values)
        {
            var dictionary = new Dictionary<string, string?>();
            foreach (var (name, value) in values)
                dictionary[name] = value;

            return new ResolvedAppSettings(dictionary, new HashSet<string>(), "hash");
        }

        /// <summary>
        /// Builds a conf that sets only the given settings, each with a literal value.
        /// </summary>
        static V1AppInstanceConf Conf(params (string Name, string Value)[] values)
        {
            var settings = new List<V1AppSetting>();
            foreach (var (name, value) in values)
                settings.Add(new V1AppSetting { Name = name, Value = value });

            return new V1AppInstanceConf { Settings = settings };
        }

        /// <summary>
        /// An empty conf reports no change.
        /// </summary>
        [TestMethod]
        public void EmptyConfChangesNothing()
        {
            Assert.IsFalse(V1AppInstanceController.ApplyToApi(Existing(), new V1AppInstanceConf(), null, false, null));
        }

        /// <summary>
        /// Settings matching Seq's report no change, including a password Seq does not return and an empty setting the
        /// conf leaves out, as long as they have not changed since they were last sent.
        /// </summary>
        [TestMethod]
        public void SettingsMatchingSeqChangeNothing()
        {
            var settings = Settings(("To", "ops@example.com"), ("Host", "smtp.example.com"), ("Password", "s3cret"));
            Assert.IsFalse(V1AppInstanceController.ApplyToApi(Existing(), Conf(("To", "ops@example.com"), ("Host", "smtp.example.com"), ("Password", "s3cret")), settings, false, null));
        }

        /// <summary>
        /// When the settings have changed since they were last sent, the new value of one Seq does not return is sent
        /// along with the others, and an empty setting the conf leaves out is dropped.
        /// </summary>
        [TestMethod]
        public void ChangedHiddenSettingIsSentWithEveryOther()
        {
            var instance = Existing();
            var settings = Settings(("To", "ops@example.com"), ("Host", "smtp.example.com"), ("Password", "n3w"));

            Assert.IsTrue(V1AppInstanceController.ApplyToApi(instance, Conf(("To", "ops@example.com"), ("Host", "smtp.example.com"), ("Password", "n3w")), settings, true, null));
            Assert.AreEqual("n3w", instance.Settings["Password"]);
            Assert.AreEqual("ops@example.com", instance.Settings["To"]);
            Assert.IsFalse(instance.Settings.ContainsKey("Port"));
        }

        /// <summary>
        /// Settings the conf leaves out are removed, including one Seq does not return, and this is reported as a
        /// change.
        /// </summary>
        [TestMethod]
        public void SettingsLeftOutAreCleared()
        {
            var instance = Existing();
            Assert.IsTrue(V1AppInstanceController.ApplyToApi(instance, Conf(("To", "ops@example.com")), Settings(("To", "ops@example.com")), false, null));
            Assert.AreEqual(1, instance.Settings.Count);
            Assert.IsFalse(instance.Settings.ContainsKey("Password"));
        }

        /// <summary>
        /// A checkbox Seq has filled in as False is not a change when the app's checkboxes are known, but is one when
        /// they are not.
        /// </summary>
        [TestMethod]
        public void CheckboxSeqFilledInIsNotAChange()
        {
            var instance = Existing();
            instance.Settings["EnableSsl"] = "False";
            var settings = Settings(("To", "ops@example.com"), ("Host", "smtp.example.com"), ("Password", "s3cret"));
            var conf = Conf(("To", "ops@example.com"), ("Host", "smtp.example.com"), ("Password", "s3cret"));

            Assert.IsFalse(V1AppInstanceController.ApplyToApi(instance, conf, settings, false, null, new HashSet<string> { "EnableSsl" }));
            Assert.IsTrue(V1AppInstanceController.ApplyToApi(instance, conf, settings, false, null));
        }

        /// <summary>
        /// The scalar fields the conf sets are applied, with the suppression time parsed and the streamed signal
        /// expression set to the resolved one, and privileged invocation, which only Seq sets, keeps Seq's value.
        /// </summary>
        [TestMethod]
        public void ScalarsAreApplied()
        {
            var instance = Existing();
            var conf = new V1AppInstanceConf
            {
                Title = "Pager",
                InvocationOverridableSettings = ["To", "Host"],
                AcceptDirectInvocation = false,
                AcceptStreamedEvents = true,
                StreamedSignalExpression = new() { SignalRef = new() { Id = "signal-1" } },
                SuppressionTime = "5m",
                EventsPerSuppressionWindow = 3,
                InputSettings = new() { MinimumLevel = Alethic.Seq.Operator.Shared.V1LogEventLevel.Warning },
            };

            Assert.IsTrue(V1AppInstanceController.ApplyToApi(instance, conf, null, false, SignalExpressionPart.Signal("signal-1")));
            Assert.AreEqual("Pager", instance.Title);
            CollectionAssert.AreEqual(new[] { "To", "Host" }, instance.InvocationOverridableSettings);
            Assert.IsFalse(instance.AcceptDirectInvocation);
            Assert.IsTrue(instance.AcceptPrivilegedInvocation);
            Assert.IsTrue(instance.AcceptStreamedEvents);
            Assert.AreEqual("signal-1", instance.StreamedSignalExpression.SignalId);
            Assert.AreEqual(TimeSpan.FromMinutes(5), instance.SuppressionTime);
            Assert.AreEqual(3, instance.EventsPerSuppressionWindow);
            Assert.AreEqual(global::Seq.Api.Model.LogEvents.LogEventLevel.Warning, instance.InputSettings.MinimumLevel);
        }

        /// <summary>
        /// Applied properties take any JSON value, and are sent to Seq as that same JSON.
        /// </summary>
        [TestMethod]
        public void AppliedPropertiesTakeAnyJsonValue()
        {
            var instance = Existing();
            var conf = new V1AppInstanceConf
            {
                InputSettings = new()
                {
                    AppliedProperties = new Dictionary<string, JsonNode?>
                    {
                        ["Source"] = "pager",
                        ["Priority"] = 3,
                        ["Urgent"] = true,
                        ["Tags"] = new JsonArray("a", "b"),
                        ["Missing"] = null,
                    },
                },
            };

            Assert.IsTrue(V1AppInstanceController.ApplyToApi(instance, conf, null, false, null));
            var applied = instance.InputSettings.AppliedProperties.ToDictionary(i => i.Name, i => Newtonsoft.Json.JsonConvert.SerializeObject(i.Value));
            Assert.AreEqual("\"pager\"", applied["Source"]);
            Assert.AreEqual("3", applied["Priority"]);
            Assert.AreEqual("true", applied["Urgent"]);
            Assert.AreEqual("[\"a\",\"b\"]", applied["Tags"]);
            Assert.AreEqual("null", applied["Missing"]);

            // applying it again, to what Seq now holds, is not a change
            Assert.IsFalse(V1AppInstanceController.ApplyToApi(instance, conf, null, false, null));
        }

        /// <summary>
        /// Applied properties Seq holds with equal values, such as a number Seq read back as a decimal, are not a change.
        /// </summary>
        [TestMethod]
        public void AppliedPropertiesCompareByValue()
        {
            var instance = Existing();
            instance.InputSettings.AppliedProperties.Add(new EventPropertyPart("Priority", 3.0m));

            var conf = new V1AppInstanceConf { InputSettings = new() { AppliedProperties = new Dictionary<string, JsonNode?> { ["Priority"] = 3 } } };
            Assert.IsFalse(V1AppInstanceController.ApplyToApi(instance, conf, null, false, null));
        }

        /// <summary>
        /// Status shows the applied properties of an input app instance as the JSON values Seq holds.
        /// </summary>
        [TestMethod]
        public void InfoShowsAppliedPropertiesAsJson()
        {
            var instance = Existing();
            instance.IsInput = true;
            instance.InputSettings.AppliedProperties.Add(new EventPropertyPart("Source", "pager"));
            instance.InputSettings.AppliedProperties.Add(new EventPropertyPart("Priority", 3L));

            var info = V1AppInstanceController.ToInfo(instance, new Dictionary<string, HashSet<string>>());
            Assert.AreEqual("\"pager\"", info.InputSettings!.AppliedProperties!["Source"]!.ToJsonString());
            Assert.AreEqual("3", info.InputSettings.AppliedProperties["Priority"]!.ToJsonString());
        }

        /// <summary>
        /// Invocation overridable settings matching Seq's are not a change.
        /// </summary>
        [TestMethod]
        public void OverridableSettingsCompareAsASet()
        {
            Assert.IsFalse(V1AppInstanceController.ApplyToApi(Existing(), new V1AppInstanceConf { InvocationOverridableSettings = ["To"] }, null, false, null));
        }

        /// <summary>
        /// Status info shows plain settings, redacts those read from a Secret and those Seq does not return, drops
        /// empty ones, and gives the suppression time as a time span.
        /// </summary>
        [TestMethod]
        public void InfoRedactsSecretsAndHiddenValues()
        {
            var info = V1AppInstanceController.ToInfo(Existing(), AppSettingValues.PlainValues([new() { Name = "To", Value = "ops@example.com" }, new() { Name = "Host", ValueFrom = new() { SecretKeyRef = new() { Name = "smtp", Key = "host" } } }]));
            Assert.AreEqual("ops@example.com", info.Settings!["To"]);
            Assert.AreEqual(AppSettingValues.Redacted, info.Settings["Host"]);
            Assert.AreEqual(AppSettingValues.Redacted, info.Settings["Password"]);
            Assert.IsFalse(info.Settings.ContainsKey("Port"));
            Assert.AreEqual("0s", info.SuppressionTime);
        }

        /// <summary>
        /// An empty conf passes validation, and one is rejected that names the app by both ID and reference, gives a
        /// reference without a name, a setting without a value, an empty overridable setting name, an empty union, a
        /// suppression time that is not a time span, or a negative number of events per suppression window.
        /// </summary>
        [TestMethod]
        public void ConfValidation()
        {
            Assert.IsNull(new V1AppInstanceConf().Validate());
            Assert.IsNotNull(new V1AppInstanceConf { AppRef = new() { Name = "email", Id = "hostedapp-1" } }.Validate());
            Assert.IsNotNull(new V1AppInstanceConf { AppRef = new() }.Validate());
            Assert.IsNotNull(new V1AppInstanceConf { Settings = [new() { Name = "To" }] }.Validate());
            Assert.IsNotNull(new V1AppInstanceConf { InvocationOverridableSettings = [""] }.Validate());
            Assert.IsNotNull(new V1AppInstanceConf { StreamedSignalExpression = new() { Union = [] } }.Validate());
            Assert.IsNotNull(new V1AppInstanceConf { SuppressionTime = "soon" }.Validate());
            Assert.IsNotNull(new V1AppInstanceConf { EventsPerSuppressionWindow = -1 }.Validate());
        }

    }

}
