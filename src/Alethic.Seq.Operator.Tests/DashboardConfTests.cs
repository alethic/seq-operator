using System.Linq;

using Alethic.Seq.Operator.Dashboards;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers which dashboard configurations pass validation and which are rejected, and which Signal resources they
    /// reference.
    /// </summary>
    [TestClass]
    public class DashboardConfTests
    {

        /// <summary>
        /// A dashboard conf with a single chart holding the given query.
        /// </summary>
        static V1DashboardConf WithQuery(V1DashboardChartQuery query) => new() { Charts = [new() { Title = "Errors", Queries = [query] }] };

        /// <summary>
        /// A conf that sets nothing passes validation.
        /// </summary>
        [TestMethod]
        public void EmptyConfIsValid()
        {
            Assert.IsNull(new V1DashboardConf().Validate());
        }

        /// <summary>
        /// A conf setting every field, with signal expressions at each level, passes validation.
        /// </summary>
        [TestMethod]
        public void FullConfIsValid()
        {
            var conf = new V1DashboardConf
            {
                Title = "Orders",
                Protected = true,
                SignalExpression = new() { SignalRef = new() { Name = "orders" } },
                Charts =
                [
                    new()
                    {
                        Title = "Errors",
                        Description = "Errors by service",
                        SignalExpression = new() { Union = [new() { SignalRef = new() { Id = "signal-m33301" } }, new() { SignalRef = new() { Name = "payments" } }] },
                        DisplayStyle = new() { WidthColumns = 12, HeightRows = 2 },
                        Queries =
                        [
                            new()
                            {
                                Measurements = [new() { Label = "count", Value = "count(*)" }],
                                Where = "@Level = 'Error'",
                                SignalExpression = new() { SignalRef = new() { Name = "checkout" } },
                                GroupBy = ["Service"],
                                DisplayStyle = new() { Type = V1DashboardMeasurementDisplayType.Bar, BarOverlaySum = true, Palette = V1DashboardMeasurementDisplayPalette.Reds },
                                Having = "count > 0",
                                OrderBy = ["count desc"],
                                Limit = 10,
                            },
                        ],
                    },
                ],
            };

            Assert.IsNull(conf.Validate());
        }

        /// <summary>
        /// A dashboard title, if set, cannot be blank: that would write an untitled dashboard to Seq.
        /// </summary>
        [TestMethod]
        public void DashboardTitleCannotBeBlank()
        {
            Assert.AreEqual("title cannot be empty", new V1DashboardConf { Title = "" }.Validate());
            Assert.AreEqual("title cannot be empty", new V1DashboardConf { Title = " " }.Validate());
            Assert.IsNull(new V1DashboardConf { Title = "Orders" }.Validate());
        }

        /// <summary>
        /// A chart that is empty or has no title is rejected: the title is how a chart is matched to the one Seq has.
        /// </summary>
        [TestMethod]
        public void ChartNeedsTitle()
        {
            Assert.AreEqual("charts[0] is empty", new V1DashboardConf { Charts = [null!] }.Validate());
            Assert.AreEqual("charts[0].title is required", new V1DashboardConf { Charts = [new()] }.Validate());
            Assert.AreEqual("charts[1].title is required", new V1DashboardConf { Charts = [new() { Title = "A" }, new() { Title = " " }] }.Validate());
        }

        /// <summary>
        /// A chart width outside one to twelve columns, or a height under one row, is rejected.
        /// </summary>
        [TestMethod]
        [DataRow(0, null, "charts[0].displayStyle.widthColumns must be from 1 to 12")]
        [DataRow(13, null, "charts[0].displayStyle.widthColumns must be from 1 to 12")]
        [DataRow(null, 0, "charts[0].displayStyle.heightRows must be at least 1")]
        [DataRow(1, 1, null)]
        [DataRow(12, 4, null)]
        public void ChartSizeIsChecked(int? width, int? height, string? expected)
        {
            var conf = new V1DashboardConf { Charts = [new() { Title = "A", DisplayStyle = new() { WidthColumns = width, HeightRows = height } }] };
            Assert.AreEqual(expected, conf.Validate());
        }

        /// <summary>
        /// A measurement needs both a value and a label: Seq refuses one without a label.
        /// </summary>
        [TestMethod]
        public void MeasurementNeedsValueAndLabel()
        {
            Assert.AreEqual("charts[0].queries[0].measurements[0] has no value", WithQuery(new() { Measurements = [new() { Label = "count" }] }).Validate());
            Assert.AreEqual("charts[0].queries[0].measurements[1] has no label", WithQuery(new() { Measurements = [new() { Label = "a", Value = "count(*)" }, new() { Value = "count(*)" }] }).Validate());
        }

        /// <summary>
        /// Empty queries, group by or order by expressions, and negative limits are rejected.
        /// </summary>
        [TestMethod]
        public void QueryFieldsAreChecked()
        {
            Assert.AreEqual("charts[0].queries[0] is empty", new V1DashboardConf { Charts = [new() { Title = "A", Queries = [null!] }] }.Validate());
            Assert.AreEqual("charts[0].queries[0].groupBy[0] is empty", WithQuery(new() { GroupBy = [""] }).Validate());
            Assert.AreEqual("charts[0].queries[0].orderBy[0] is empty", WithQuery(new() { OrderBy = [" "] }).Validate());
            Assert.AreEqual("charts[0].queries[0].limit cannot be negative", WithQuery(new() { Limit = -1 }).Validate());
            Assert.IsNull(WithQuery(new() { Limit = 0 }).Validate());
        }

        /// <summary>
        /// A join needs a set function call and an alias; its kind may be left out.
        /// </summary>
        [TestMethod]
        public void JoinsAreChecked()
        {
            Assert.AreEqual("charts[0].queries[0].joins[0] is empty", WithQuery(new() { Joins = [null!] }).Validate());
            Assert.AreEqual("charts[0].queries[0].joins[0].setFunctionCall is required", WithQuery(new() { Joins = [new() { Alias = "r" }] }).Validate());
            Assert.AreEqual("charts[0].queries[0].joins[0].alias is required", WithQuery(new() { Joins = [new() { SetFunctionCall = "unnest(@Resource)" }] }).Validate());
            Assert.IsNull(WithQuery(new() { DataSource = Shared.V1DataSource.Series, Joins = [new() { SetFunctionCall = "unnest(@Resource)", Alias = "r" }] }).Validate());
        }

        /// <summary>
        /// A signal expression at any level is validated, with its path in the message.
        /// </summary>
        [TestMethod]
        public void SignalExpressionsAreCheckedAtEveryLevel()
        {
            var both = new Shared.V1SignalExpression { SignalRef = new() { Name = "a" }, Union = [new() { SignalRef = new() { Name = "b" } }] };

            Assert.AreEqual("signalExpression must set exactly one of signalRef, union and intersection", new V1DashboardConf { SignalExpression = both }.Validate());
            Assert.AreEqual("charts[0].signalExpression must set exactly one of signalRef, union and intersection", new V1DashboardConf { Charts = [new() { Title = "A", SignalExpression = both }] }.Validate());
            Assert.AreEqual("charts[0].queries[0].signalExpression must set exactly one of signalRef, union and intersection", WithQuery(new() { SignalExpression = both }).Validate());
            Assert.IsNull(new V1DashboardConf { SignalExpression = new() }.Validate());
        }

        /// <summary>
        /// The signal references are gathered from the dashboard, its charts and their queries, by name and by ID: an ID
        /// needs no resolving, but does need checking against ReferenceGrants.
        /// </summary>
        [TestMethod]
        public void SignalReferencesComeFromEveryLevel()
        {
            var conf = new V1DashboardConf
            {
                SignalExpression = new() { SignalRef = new() { Name = "orders" } },
                Charts =
                [
                    new() { Title = "A", SignalExpression = new() { Intersection = [new() { SignalRef = new() { Id = "signal-1" } }, new() { SignalRef = new() { Name = "payments", Namespace = "shop" } }] } },
                    new() { Title = "B", Queries = [new(), new() { SignalExpression = new() { SignalRef = new() { Name = "checkout" } } }] },
                ],
            };

            CollectionAssert.AreEqual(new[] { "orders", "signal-1", "payments", "checkout" }, conf.SignalReferences().Select(i => i.Name ?? i.Id).ToArray());
            Assert.AreEqual("shop", conf.SignalReferences().ElementAt(2).Namespace);
        }

    }

}
