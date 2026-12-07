using System;
using System.Collections.Generic;

using Alethic.Seq.Operator.AppInstances;
using Alethic.Seq.Operator.Shared;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.AppInstances;
using Seq.Api.Model.Inputs;
using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.Tests
{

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

        static ResolvedAppSettings Settings(params (string Name, string? Value)[] values)
        {
            var dictionary = new Dictionary<string, string?>();
            foreach (var (name, value) in values)
                dictionary[name] = value;

            return new ResolvedAppSettings(dictionary, new HashSet<string>(), "hash");
        }

        static AppInstanceConf Conf(params (string Name, string Value)[] values)
        {
            var settings = new List<AppSetting>();
            foreach (var (name, value) in values)
                settings.Add(new AppSetting { Name = name, Value = value });

            return new AppInstanceConf { Settings = settings };
        }

        [TestMethod]
        public void EmptyConfChangesNothing()
        {
            Assert.IsFalse(V1AppInstanceController.ApplyToApi(Existing(), new AppInstanceConf(), null, false, null));
        }

        [TestMethod]
        public void SettingsMatchingSeqChangeNothing()
        {
            var settings = Settings(("To", "ops@example.com"), ("Host", "smtp.example.com"), ("Password", "s3cret"));
            Assert.IsFalse(V1AppInstanceController.ApplyToApi(Existing(), Conf(("To", "ops@example.com"), ("Host", "smtp.example.com"), ("Password", "s3cret")), settings, false, null));
        }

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

        [TestMethod]
        public void SettingsLeftOutAreCleared()
        {
            var instance = Existing();
            Assert.IsTrue(V1AppInstanceController.ApplyToApi(instance, Conf(("To", "ops@example.com")), Settings(("To", "ops@example.com")), false, null));
            Assert.AreEqual(1, instance.Settings.Count);
            Assert.IsFalse(instance.Settings.ContainsKey("Password"));
        }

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

        [TestMethod]
        public void ScalarsAreApplied()
        {
            var instance = Existing();
            var conf = new AppInstanceConf
            {
                Title = "Pager",
                InvocationOverridableSettings = ["To", "Host"],
                AcceptDirectInvocation = false,
                AcceptStreamedEvents = true,
                StreamedSignalExpression = new() { Id = "signal-1" },
                SuppressionTime = "00:05:00",
                EventsPerSuppressionWindow = 3,
                InputSettings = new() { MinimumLevel = Alethic.Seq.Operator.Shared.LogEventLevel.Warning },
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

        [TestMethod]
        public void OverridableSettingsCompareAsASet()
        {
            Assert.IsFalse(V1AppInstanceController.ApplyToApi(Existing(), new AppInstanceConf { InvocationOverridableSettings = ["To"] }, null, false, null));
        }

        [TestMethod]
        public void InfoRedactsSecretsAndHiddenValues()
        {
            var info = V1AppInstanceController.ToInfo(Existing(), new HashSet<string> { "Host" });
            Assert.AreEqual("ops@example.com", info.Settings!["To"]);
            Assert.AreEqual(AppSettingValues.Redacted, info.Settings["Host"]);
            Assert.AreEqual(AppSettingValues.Redacted, info.Settings["Password"]);
            Assert.IsFalse(info.Settings.ContainsKey("Port"));
            Assert.AreEqual("00:00:00", info.SuppressionTime);
        }

        [TestMethod]
        public void ConfValidation()
        {
            Assert.IsNull(new AppInstanceConf().Validate());
            Assert.IsNotNull(new AppInstanceConf { AppId = "hostedapp-1", AppRef = new() { Name = "email" } }.Validate());
            Assert.IsNotNull(new AppInstanceConf { AppRef = new() }.Validate());
            Assert.IsNotNull(new AppInstanceConf { Settings = [new() { Name = "To" }] }.Validate());
            Assert.IsNotNull(new AppInstanceConf { InvocationOverridableSettings = [""] }.Validate());
            Assert.IsNotNull(new AppInstanceConf { StreamedSignalExpression = new() { Union = [] } }.Validate());
            Assert.IsNotNull(new AppInstanceConf { SuppressionTime = "soon" }.Validate());
            Assert.IsNotNull(new AppInstanceConf { EventsPerSuppressionWindow = -1 }.Validate());
        }

    }

}
