using System.Linq;

using Alethic.Seq.Operator.Workspaces;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Signals;
using Seq.Api.Model.Workspaces;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers how a V1WorkspaceConf is applied to a workspace read from Seq, and how the conf is validated.
    /// </summary>
    [TestClass]
    public class WorkspaceTests
    {

        /// <summary>
        /// Gives a Signal resource referenced by name the ID <c>signal-</c> followed by its name.
        /// </summary>
        static string SignalIdOf(V1EntityReference reference) => reference.Id ?? $"signal-{reference.Name}";

        /// <summary>
        /// A shared workspace as Seq might return it.
        /// </summary>
        static WorkspaceEntity Existing() => new()
        {
            Id = "workspace-1",
            Title = "Orders",
            IsProtected = false,
            DefaultSignalExpression = SignalExpressionPart.Signal("signal-orders"),
            Content = new WorkspaceContentPart { SignalIds = ["signal-orders", "signal-m33301"], QueryIds = ["sqlquery-1"], DashboardIds = [], ViewIds = [] },
        };

        /// <summary>
        /// A conf matching the workspace Seq has reports no change.
        /// </summary>
        [TestMethod]
        public void MatchingConfChangesNothing()
        {
            var conf = new V1WorkspaceConf
            {
                Title = "Orders",
                Protected = false,
                DefaultSignalExpression = new() { SignalRef = new() { Name = "orders" } },
                Content = new() { SignalRefs = [new() { Name = "orders" }, new() { Id = "signal-m33301" }] },
            };
            var content = new V1WorkspaceController.ResolvedContent(["signal-orders", "signal-m33301"], null, null, null);
            Assert.IsFalse(V1WorkspaceController.ApplyToApi(Existing(), conf, SignalIdOf, content));
        }

        /// <summary>
        /// A content list that is set replaces Seq's, one left out is kept, and an empty one clears it.
        /// </summary>
        [TestMethod]
        public void ContentListsReplaceSeqs()
        {
            var workspace = Existing();
            var conf = new V1WorkspaceConf { Content = new() { SqlQueryRefs = [], DashboardRefs = [new() { Name = "orders" }] } };
            var content = new V1WorkspaceController.ResolvedContent(null, [], ["dashboard-7"], null);
            Assert.IsTrue(V1WorkspaceController.ApplyToApi(workspace, conf, SignalIdOf, content));
            CollectionAssert.AreEqual(new[] { "signal-orders", "signal-m33301" }, workspace.Content.SignalIds);
            Assert.AreEqual(0, workspace.Content.QueryIds.Count);
            CollectionAssert.AreEqual(new[] { "dashboard-7" }, workspace.Content.DashboardIds);

            var info = V1WorkspaceController.ToInfo(workspace);
            CollectionAssert.AreEqual(new[] { "dashboard-7" }, info.Content!.DashboardIds!.ToArray());
            Assert.AreEqual("signal-orders", info.DefaultSignalExpression);
        }

        /// <summary>
        /// The title, description, protection and default signal expression are applied, and <c>{}</c> clears the
        /// expression.
        /// </summary>
        [TestMethod]
        public void FieldsAreApplied()
        {
            var workspace = Existing();
            var conf = new V1WorkspaceConf { Title = "Shop", Description = "The shop", Protected = true, DefaultSignalExpression = new() };
            Assert.IsTrue(V1WorkspaceController.ApplyToApi(workspace, conf, SignalIdOf, null));
            Assert.AreEqual("Shop", workspace.Title);
            Assert.AreEqual("The shop", workspace.Description);
            Assert.IsTrue(workspace.IsProtected);
            Assert.IsNull(workspace.DefaultSignalExpression);
        }

        /// <summary>
        /// Signals referenced in the default expression and the content are all listed, by name and by ID, so that each
        /// is resolved or checked against ReferenceGrants.
        /// </summary>
        [TestMethod]
        public void SignalReferencesCoverExpressionAndContent()
        {
            var conf = new V1WorkspaceConf
            {
                DefaultSignalExpression = new() { SignalRef = new() { Name = "orders" } },
                Content = new() { SignalRefs = [new() { Name = "errors" }, new() { Id = "signal-m33301" }] },
            };
            CollectionAssert.AreEqual(new[] { "orders", "errors", "signal-m33301" }, conf.SignalReferences().Select(i => i.Name ?? i.Id).ToArray());
        }

        /// <summary>
        /// An empty title, a malformed reference or an empty item is refused.
        /// </summary>
        [TestMethod]
        public void InvalidConfIsRefused()
        {
            Assert.IsNull(new V1WorkspaceConf { Title = "Orders", Content = new() { MetricsViewRefs = [new() { Id = "view-1" }] } }.Validate());
            Assert.IsNotNull(new V1WorkspaceConf { Title = "" }.Validate());
            Assert.IsNotNull(new V1WorkspaceConf { Content = new() { DashboardRefs = [new() { Name = "a", Id = "dashboard-1" }] } }.Validate());
            Assert.IsNotNull(new V1WorkspaceConf { Content = new() { SqlQueryRefs = [null!] } }.Validate());
        }

    }

}
