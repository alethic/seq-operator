using System;

using Alethic.Seq.Operator.Apps;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Apps;

namespace Alethic.Seq.Operator.Tests
{

    [TestClass]
    public class AppTests
    {

        static AppEntity Installed() => new()
        {
            Id = "hostedapp-1",
            Name = "HTML Email",
            Package = new AppPackagePart() { PackageId = "Seq.App.EmailPlus", Version = "4.0.0", NuGetFeedId = "nugetfeed-1" },
            AvailableSettings = [new AppSettingPart() { Name = "Password", Type = "Password", IsOptional = true }],
        };

        [TestMethod]
        public void SameVersionNeedsNoUpdate()
        {
            Assert.IsNull(V1AppController.GetUpdate(Installed(), new AppConf { PackageId = "seq.app.emailplus", Version = "4.0.0" }, "nugetfeed-1"));
        }

        [TestMethod]
        public void NewVersionIsAnUpdate()
        {
            Assert.AreEqual("4.1.0", V1AppController.GetUpdate(Installed(), new AppConf { Version = "4.1.0" }, "nugetfeed-1"));
        }

        [TestMethod]
        public void PackageCannotChange()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => V1AppController.GetUpdate(Installed(), new AppConf { PackageId = "Seq.App.Slack", Version = "4.0.0" }, "nugetfeed-1"));
        }

        [TestMethod]
        public void FeedCannotChange()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => V1AppController.GetUpdate(Installed(), new AppConf { Version = "4.0.0" }, "nugetfeed-2"));
        }

        [TestMethod]
        public void InfoListsSettings()
        {
            var info = V1AppController.ToInfo(Installed());
            Assert.AreEqual("Seq.App.EmailPlus", info.PackageId);
            Assert.AreEqual("nugetfeed-1", info.FeedId);
            Assert.AreEqual("Password", info.AvailableSettings![0].Type);
        }

        [TestMethod]
        public void ConfValidation()
        {
            Assert.IsNull(new AppConf { PackageId = "Seq.App.EmailPlus", Version = "4.0.0" }.Validate());
            Assert.IsNotNull(new AppConf { PackageId = "Seq.App.EmailPlus" }.Validate());
            Assert.IsNotNull(new AppConf { PackageId = " ", Version = "4.0.0" }.Validate());
            Assert.IsNotNull(new AppConf { Version = "4.0.0", FeedId = "nugetfeed-1", FeedRef = new() { Name = "private" } }.Validate());
            Assert.IsNotNull(new AppConf { Version = "4.0.0", FeedRef = new() }.Validate());
        }

    }

}
