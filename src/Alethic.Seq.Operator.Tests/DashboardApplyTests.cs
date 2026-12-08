using System;
using System.Collections.Generic;
using System.Linq;

using Alethic.Seq.Operator.Dashboards;
using Alethic.Seq.Operator.Shared;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Dashboarding;
using Seq.Api.Model.Shared;
using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers how a V1DashboardConf is applied to a dashboard read from Seq, and how that dashboard is reported back as
    /// status info.
    /// </summary>
    [TestClass]
    public class DashboardApplyTests
    {

        /// <summary>
        /// Gives a Signal resource referenced by name the ID <c>signal-</c> followed by its name.
        /// </summary>
        static string SignalIdOf(V1EntityReference reference) => $"signal-{reference.Name}";

        /// <summary>
        /// A dashboard as Seq might return it: two charts, the first with a query that sets every field.
        /// </summary>
        /// <returns></returns>
        static DashboardEntity Existing() => new()
        {
            Id = "dashboard-1",
            OwnerId = null,
            Title = "Orders",
            IsProtected = false,
            SignalExpression = SignalExpressionPart.Signal("signal-orders"),
            Charts =
            [
                new()
                {
                    Id = "chart-1",
                    Title = "Errors",
                    Description = "Errors by service",
                    SignalExpression = SignalExpressionPart.Signal("signal-m33301"),
                    DisplayStyle = new() { WidthColumns = 8, HeightRows = 1 },
                    Queries =
                    [
                        new()
                        {
                            Id = "chartquery-1",
                            Measurements = [new() { Value = "count(*)", Label = "count" }],
                            Where = "Environment = 'production'",
                            GroupBy = ["Service"],
                            DisplayStyle = new() { Type = MeasurementDisplayType.Bar, BarOverlaySum = true, Palette = MeasurementDisplayPalette.Reds },
                            Having = "count > 0",
                            OrderBy = ["count desc"],
                            Limit = 10,
                        },
                    ],
                },
                new()
                {
                    Id = "chart-2",
                    Title = "Event types",
                    DisplayStyle = new() { WidthColumns = 4, HeightRows = 1 },
                    Queries = [new() { Id = "chartquery-2", DataSource = DataSource.Series, Joins = [new() { Kind = JoinKind.Lateral, SetFunctionCall = "unnest(@Resource)", Alias = "r" }], Measurements = [new() { Value = "count(distinct(@EventType))", Label = "count" }], DisplayStyle = new() { Type = MeasurementDisplayType.Value } }],
                },
            ],
        };

        /// <summary>
        /// The conf that describes <see cref="Existing"/> exactly.
        /// </summary>
        /// <returns></returns>
        static V1DashboardConf Matching() => new()
        {
            Title = "Orders",
            Protected = false,
            SignalExpression = new() { SignalRef = new() { Name = "orders" } },
            Charts =
            [
                new()
                {
                    Title = "Errors",
                    Description = "Errors by service",
                    SignalExpression = new() { SignalRef = new() { Id = "signal-m33301" } },
                    DisplayStyle = new() { WidthColumns = 8, HeightRows = 1 },
                    Queries =
                    [
                        new()
                        {
                            Measurements = [new() { Value = "count(*)", Label = "count" }],
                            Where = "Environment = 'production'",
                            GroupBy = ["Service"],
                            DisplayStyle = new() { Type = V1DashboardMeasurementDisplayType.Bar, BarOverlaySum = true, LineShowMarkers = true, Palette = V1DashboardMeasurementDisplayPalette.Reds },
                            Having = "count > 0",
                            OrderBy = ["count desc"],
                            Limit = 10,
                        },
                    ],
                },
                new()
                {
                    Title = "Event types",
                    DisplayStyle = new() { WidthColumns = 4 },
                    Queries = [new() { Measurements = [new() { Value = "count(distinct(@EventType))", Label = "count" }], DisplayStyle = new() { Type = V1DashboardMeasurementDisplayType.Value } }],
                },
            ],
        };

        /// <summary>
        /// An empty conf reports no change and leaves the dashboard as Seq has it.
        /// </summary>
        [TestMethod]
        public void EmptyConfChangesNothing()
        {
            var dashboard = Existing();
            Assert.IsFalse(V1DashboardController.ApplyToApi(dashboard, new V1DashboardConf(), SignalIdOf));
            Assert.AreEqual(2, dashboard.Charts.Count);
            Assert.AreEqual("signal-orders", SignalExpressions.ToInfo(dashboard.SignalExpression));
        }

        /// <summary>
        /// A conf that describes the dashboard as Seq has it reports no change, so an unchanged dashboard is not
        /// rewritten on each reconcile, and the charts and queries keep their IDs.
        /// </summary>
        [TestMethod]
        public void MatchingConfChangesNothing()
        {
            var dashboard = Existing();
            Assert.IsFalse(V1DashboardController.ApplyToApi(dashboard, Matching(), SignalIdOf));
            CollectionAssert.AreEqual(new[] { "chart-1", "chart-2" }, dashboard.Charts.Select(i => i.Id).ToArray());
            Assert.AreEqual("chartquery-1", dashboard.Charts[0].Queries[0].Id);
        }

        /// <summary>
        /// Charts that leave out their description, signal expression, size and queries keep what Seq has for the
        /// charts with their titles, and so change nothing.
        /// </summary>
        [TestMethod]
        public void ChartsGivingOnlyTitlesChangeNothing()
        {
            var dashboard = Existing();
            Assert.IsFalse(V1DashboardController.ApplyToApi(dashboard, new V1DashboardConf { Charts = [new() { Title = "Errors" }, new() { Title = "Event types" }] }, SignalIdOf));
        }

        /// <summary>
        /// A query that leaves out every field keeps what Seq has for the query in its place, and so changes nothing.
        /// </summary>
        [TestMethod]
        public void EmptyQueryChangesNothing()
        {
            var dashboard = Existing();
            Assert.IsFalse(V1DashboardController.ApplyToApi(dashboard, new V1DashboardConf { Charts = [new() { Title = "Errors", Queries = [new()] }, new() { Title = "Event types" }] }, SignalIdOf));
        }

        /// <summary>
        /// The title, protection and signal expression are applied, with Signal resources resolved to their IDs.
        /// </summary>
        [TestMethod]
        public void DashboardFieldsAreApplied()
        {
            var dashboard = Existing();
            var conf = new V1DashboardConf
            {
                Title = "Shop",
                Protected = true,
                SignalExpression = new() { Union = [new() { SignalRef = new() { Name = "orders" } }, new() { SignalRef = new() { Name = "payments" } }] },
            };

            Assert.IsTrue(V1DashboardController.ApplyToApi(dashboard, conf, SignalIdOf));
            Assert.AreEqual("Shop", dashboard.Title);
            Assert.IsTrue(dashboard.IsProtected);
            Assert.AreEqual(SignalExpressions.ToInfo(SignalExpressionPart.Union(SignalExpressionPart.Signal("signal-orders"), SignalExpressionPart.Signal("signal-payments"))), SignalExpressions.ToInfo(dashboard.SignalExpression));
        }

        /// <summary>
        /// <c>{}</c> clears the dashboard's signal expression.
        /// </summary>
        [TestMethod]
        public void EmptySignalExpressionClearsIt()
        {
            var dashboard = Existing();
            Assert.IsTrue(V1DashboardController.ApplyToApi(dashboard, new V1DashboardConf { SignalExpression = new() }, SignalIdOf));
            Assert.IsNull(dashboard.SignalExpression);
        }

        /// <summary>
        /// Changing a query field rewrites the dashboard, keeping the IDs of the chart and query it changes and every
        /// field the conf leaves out.
        /// </summary>
        [TestMethod]
        public void QueryChangeKeepsIdsAndUnsetFields()
        {
            var dashboard = Existing();
            var conf = new V1DashboardConf
            {
                Charts =
                [
                    new() { Title = "Errors", Queries = [new() { Where = "", Limit = 0, DisplayStyle = new() { Type = V1DashboardMeasurementDisplayType.Line, LineFillToZeroY = true } }] },
                    new() { Title = "Event types" },
                ],
            };

            Assert.IsTrue(V1DashboardController.ApplyToApi(dashboard, conf, SignalIdOf));

            var chart = dashboard.Charts[0];
            Assert.AreEqual("chart-1", chart.Id);
            Assert.AreEqual("Errors by service", chart.Description);
            Assert.AreEqual(8, chart.DisplayStyle.WidthColumns);
            Assert.AreEqual("signal-m33301", SignalExpressions.ToInfo(chart.SignalExpression));

            var query = chart.Queries.Single();
            Assert.AreEqual("chartquery-1", query.Id);
            Assert.IsNull(query.Where);
            Assert.IsNull(query.Limit);
            Assert.AreEqual(MeasurementDisplayType.Line, query.DisplayStyle.Type);
            Assert.IsTrue(query.DisplayStyle.LineFillToZeroY);
            Assert.IsTrue(query.DisplayStyle.BarOverlaySum);
            Assert.AreEqual(MeasurementDisplayPalette.Reds, query.DisplayStyle.Palette);
            Assert.AreEqual("count > 0", query.Having);
            CollectionAssert.AreEqual(new[] { "Service" }, query.GroupBy);
            CollectionAssert.AreEqual(new[] { "count desc" }, query.OrderBy);
            Assert.AreEqual("count", query.Measurements.Single().Label);
        }

        /// <summary>
        /// Reordering the charts moves each with its ID and settings, and a chart whose title Seq does not have is new:
        /// it has no ID and takes Seq's defaults. A chart left out of the list is removed.
        /// </summary>
        [TestMethod]
        public void ChartsAreMatchedByTitle()
        {
            var dashboard = Existing();
            var conf = new V1DashboardConf
            {
                Charts =
                [
                    new() { Title = "Event types" },
                    new() { Title = "Latency", Queries = [new() { Measurements = [new() { Label = "p95", Value = "percentile(Elapsed, 95)" }] }] },
                    new() { Title = "Errors" },
                ],
            };

            Assert.IsTrue(V1DashboardController.ApplyToApi(dashboard, conf, SignalIdOf));
            CollectionAssert.AreEqual(new[] { "chart-2", null, "chart-1" }, dashboard.Charts.Select(i => i.Id).ToArray());
            Assert.AreEqual(4, dashboard.Charts[0].DisplayStyle.WidthColumns);
            Assert.AreEqual("chartquery-2", dashboard.Charts[0].Queries.Single().Id);

            var latency = dashboard.Charts[1];
            Assert.AreEqual(6, latency.DisplayStyle.WidthColumns);
            Assert.AreEqual(1, latency.DisplayStyle.HeightRows);
            Assert.IsNull(latency.Description);
            Assert.IsNull(latency.Queries.Single().Id);
            Assert.AreEqual(MeasurementDisplayType.Line, latency.Queries.Single().DisplayStyle.Type);
            Assert.IsTrue(latency.Queries.Single().DisplayStyle.LineShowMarkers);

            Assert.AreEqual("Errors by service", dashboard.Charts[2].Description);
            Assert.AreEqual(10, dashboard.Charts[2].Queries.Single().Limit);

            // applying it again, to what Seq now has, changes nothing
            Assert.IsFalse(V1DashboardController.ApplyToApi(dashboard, conf, SignalIdOf));
        }

        /// <summary>
        /// An empty chart list removes every chart, and an empty list of queries or measurements clears them.
        /// </summary>
        [TestMethod]
        public void EmptyListsClear()
        {
            var dashboard = Existing();
            Assert.IsTrue(V1DashboardController.ApplyToApi(dashboard, new V1DashboardConf { Charts = [] }, SignalIdOf));
            Assert.AreEqual(0, dashboard.Charts.Count);

            dashboard = Existing();
            var conf = new V1DashboardConf { Charts = [new() { Title = "Errors", Queries = [new() { Measurements = [], GroupBy = [], OrderBy = [] }] }, new() { Title = "Event types", Queries = [] }] };
            Assert.IsTrue(V1DashboardController.ApplyToApi(dashboard, conf, SignalIdOf));
            Assert.AreEqual(0, dashboard.Charts[0].Queries[0].Measurements.Count);
            Assert.AreEqual(0, dashboard.Charts[0].Queries[0].GroupBy.Count);
            Assert.AreEqual(0, dashboard.Charts[0].Queries[0].OrderBy.Count);
            Assert.AreEqual(0, dashboard.Charts[1].Queries.Count);
        }

        /// <summary>
        /// Two charts with the same title each take the place of a different chart Seq has with that title, in order.
        /// </summary>
        [TestMethod]
        public void ChartsWithTheSameTitleMatchInOrder()
        {
            var a = new ChartPart { Id = "chart-a", Title = "Same" };
            var b = new ChartPart { Id = "chart-b", Title = "Other" };
            var c = new ChartPart { Id = "chart-c", Title = "Same" };

            var matched = V1DashboardController.MatchCharts([a, b, c], ["Other", "Same", "Same", "Same"]);
            CollectionAssert.AreEqual(new[] { "chart-b", "chart-a", "chart-c", null }, matched.Select(i => i?.Id).ToArray());
        }

        /// <summary>
        /// Chart and query signal expressions are applied with Signal resources resolved, and compared in Seq's notation.
        /// </summary>
        [TestMethod]
        public void ChartAndQuerySignalExpressionsAreApplied()
        {
            var dashboard = Existing();
            var conf = new V1DashboardConf
            {
                Charts =
                [
                    new() { Title = "Errors", SignalExpression = new() { SignalRef = new() { Name = "errors" } }, Queries = [new() { SignalExpression = new() { SignalRef = new() { Name = "checkout" } } }] },
                    new() { Title = "Event types" },
                ],
            };

            Assert.IsTrue(V1DashboardController.ApplyToApi(dashboard, conf, SignalIdOf));
            Assert.AreEqual("signal-errors", SignalExpressions.ToInfo(dashboard.Charts[0].SignalExpression));
            Assert.AreEqual("signal-checkout", SignalExpressions.ToInfo(dashboard.Charts[0].Queries[0].SignalExpression));
            Assert.IsFalse(V1DashboardController.ApplyToApi(dashboard, conf, SignalIdOf));
        }

        /// <summary>
        /// The status info mirrors the dashboard, its charts and their queries as Seq has them.
        /// </summary>
        [TestMethod]
        public void InfoMirrorsSeq()
        {
            var info = V1DashboardController.ToInfo(Existing());

            Assert.AreEqual("Orders", info.Title);
            Assert.IsNull(info.OwnerId);
            Assert.IsFalse(info.Protected);
            Assert.AreEqual("signal-orders", info.SignalExpression);
            Assert.AreEqual(2, info.Charts!.Count);

            var chart = info.Charts[0];
            Assert.AreEqual("chart-1", chart.Id);
            Assert.AreEqual("Errors", chart.Title);
            Assert.AreEqual("Errors by service", chart.Description);
            Assert.AreEqual("signal-m33301", chart.SignalExpression);
            Assert.AreEqual(8, chart.DisplayStyle!.WidthColumns);
            Assert.AreEqual(1, chart.DisplayStyle.HeightRows);

            var query = chart.Queries!.Single();
            Assert.AreEqual("chartquery-1", query.Id);
            Assert.AreEqual("count", query.Measurements!.Single().Label);
            Assert.AreEqual("count(*)", query.Measurements!.Single().Value);
            Assert.AreEqual("Environment = 'production'", query.Where);
            Assert.IsNull(query.SignalExpression);
            CollectionAssert.AreEqual(new[] { "Service" }, query.GroupBy!.ToArray());
            Assert.AreEqual(V1DashboardMeasurementDisplayType.Bar, query.DisplayStyle!.Type);
            Assert.IsTrue(query.DisplayStyle.BarOverlaySum);
            Assert.IsTrue(query.DisplayStyle.LineShowMarkers);
            Assert.AreEqual(V1DashboardMeasurementDisplayPalette.Reds, query.DisplayStyle.Palette);
            Assert.AreEqual("count > 0", query.Having);
            CollectionAssert.AreEqual(new[] { "count desc" }, query.OrderBy!.ToArray());
            Assert.AreEqual(10, query.Limit);

            Assert.AreEqual(V1DataSource.Stream, query.DataSource);
            Assert.AreEqual(0, query.Joins!.Count);

            var series = info.Charts[1].Queries!.Single();
            Assert.AreEqual(V1DashboardMeasurementDisplayType.Value, series.DisplayStyle!.Type);
            Assert.IsNull(series.Limit);
            Assert.AreEqual(V1DataSource.Series, series.DataSource);
            Assert.AreEqual(V1JoinKind.Lateral, series.Joins!.Single().Kind);
            Assert.AreEqual("unnest(@Resource)", series.Joins!.Single().SetFunctionCall);
            Assert.AreEqual("r", series.Joins!.Single().Alias);
        }

        /// <summary>
        /// Rewriting the dashboard, here to change one chart and reorder the others, keeps each query's data source and
        /// joins where the spec does not set them.
        /// </summary>
        [TestMethod]
        public void RewriteKeepsDataSourceAndJoins()
        {
            var dashboard = Existing();
            var conf = new V1DashboardConf { Charts = [new() { Title = "Event types" }, new() { Title = "Errors", Description = "Changed" }] };

            Assert.IsTrue(V1DashboardController.ApplyToApi(dashboard, conf, SignalIdOf));

            var query = dashboard.Charts[0].Queries.Single();
            Assert.AreEqual("chartquery-2", query.Id);
            Assert.AreEqual(DataSource.Series, query.DataSource);
            Assert.AreEqual("unnest(@Resource)", query.Joins.Single().SetFunctionCall);
            Assert.AreEqual(JoinKind.Lateral, query.Joins.Single().Kind);
            Assert.AreEqual(DataSource.Stream, dashboard.Charts[1].Queries.Single().DataSource);

            // applying it again, to what Seq now has, changes nothing
            Assert.IsFalse(V1DashboardController.ApplyToApi(dashboard, conf, SignalIdOf));
        }

        /// <summary>
        /// A query's data source and joins are applied; joins default to lateral, and an empty list clears them.
        /// </summary>
        [TestMethod]
        public void DataSourceAndJoinsAreApplied()
        {
            var dashboard = Existing();
            var conf = new V1DashboardConf
            {
                Charts =
                [
                    new() { Title = "Errors", Queries = [new() { DataSource = V1DataSource.Series, Joins = [new() { SetFunctionCall = "unnest(@Resource.attributes)", Alias = "a" }] }] },
                    new() { Title = "Event types", Queries = [new() { DataSource = V1DataSource.Stream, Joins = [] }] },
                ],
            };

            Assert.IsTrue(V1DashboardController.ApplyToApi(dashboard, conf, SignalIdOf));

            var errors = dashboard.Charts[0].Queries.Single();
            Assert.AreEqual(DataSource.Series, errors.DataSource);
            Assert.AreEqual(JoinKind.Lateral, errors.Joins.Single().Kind);
            Assert.AreEqual("unnest(@Resource.attributes)", errors.Joins.Single().SetFunctionCall);
            Assert.AreEqual("a", errors.Joins.Single().Alias);
            Assert.AreEqual("count > 0", errors.Having);

            var types = dashboard.Charts[1].Queries.Single();
            Assert.AreEqual(DataSource.Stream, types.DataSource);
            Assert.AreEqual(0, types.Joins.Count);

            Assert.IsFalse(V1DashboardController.ApplyToApi(dashboard, conf, SignalIdOf));
        }

        /// <summary>
        /// Seq trims a query's expressions and a join's call and alias when it stores them, so a spec giving them with
        /// surrounding whitespace, such as a YAML block scalar's trailing newline, matches what Seq has. Seq keeps a
        /// description as given, so that is not trimmed.
        /// </summary>
        [TestMethod]
        public void WhitespaceSeqTrimsChangesNothing()
        {
            var dashboard = Existing();
            var conf = new V1DashboardConf
            {
                Charts =
                [
                    new()
                    {
                        Title = "Errors",
                        Queries = [new() { Measurements = [new() { Value = " count(*)\n", Label = " count " }], Where = "Environment = 'production'\n", GroupBy = [" Service "], Having = " count > 0 ", OrderBy = ["count desc\n"] }],
                    },
                    new() { Title = "Event types", Queries = [new() { Joins = [new() { SetFunctionCall = " unnest(@Resource) ", Alias = "r\n" }] }] },
                ],
            };

            Assert.IsFalse(V1DashboardController.ApplyToApi(dashboard, conf, SignalIdOf));

            Assert.IsTrue(V1DashboardController.ApplyToApi(dashboard, new V1DashboardConf { Charts = [new() { Title = "Errors", Description = "Errors by service\n" }, new() { Title = "Event types" }] }, SignalIdOf));
            Assert.AreEqual("Errors by service\n", dashboard.Charts[0].Description);
        }

        /// <summary>
        /// A where or having clause of only whitespace clears it, as Seq would.
        /// </summary>
        [TestMethod]
        public void WhitespaceOnlyClauseClearsIt()
        {
            var dashboard = Existing();
            Assert.IsTrue(V1DashboardController.ApplyToApi(dashboard, new V1DashboardConf { Charts = [new() { Title = "Errors", Queries = [new() { Where = " \n", Having = "  " }] }, new() { Title = "Event types" }] }, SignalIdOf));
            Assert.IsNull(dashboard.Charts[0].Queries[0].Where);
            Assert.IsNull(dashboard.Charts[0].Queries[0].Having);
        }

        /// <summary>
        /// Every data source Seq has maps to one of the schema's and back.
        /// </summary>
        [TestMethod]
        public void DataSourcesRoundTrip()
        {
            foreach (var source in Enum.GetValues<DataSource>())
                Assert.AreEqual(source, SeqApiMapping.ToApi(SeqApiMapping.ToInfo(source)));

            Assert.AreEqual(Enum.GetValues<DataSource>().Length, Enum.GetValues<V1DataSource>().Length);
        }

        /// <summary>
        /// Every display type and palette Seq has maps to one of the schema's and back.
        /// </summary>
        [TestMethod]
        public void DisplayTypesAndPalettesRoundTrip()
        {
            foreach (var type in Enum.GetValues<MeasurementDisplayType>())
                Assert.AreEqual(type, V1DashboardController.ToApi(V1DashboardController.ToInfo(type)));

            foreach (var palette in Enum.GetValues<MeasurementDisplayPalette>())
                Assert.AreEqual(palette, V1DashboardController.ToApi(V1DashboardController.ToInfo(palette)));

            Assert.AreEqual(Enum.GetValues<MeasurementDisplayType>().Length, Enum.GetValues<V1DashboardMeasurementDisplayType>().Length);
            Assert.AreEqual(Enum.GetValues<MeasurementDisplayPalette>().Length, Enum.GetValues<V1DashboardMeasurementDisplayPalette>().Length);
        }

    }

}
