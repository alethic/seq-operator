using Alethic.Seq.Operator.MetricsViews;
using Alethic.Seq.Operator.Shared;

using k8s.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Metrics;
using Seq.Api.Model.Shared;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers how a V1MetricsViewConf is applied to a view read from Seq, and how the conf is validated.
    /// </summary>
    [TestClass]
    public class MetricsViewTests
    {

        /// <summary>
        /// The condition Seq derives for <c>http.server.request.duration</c> as a histogram in seconds.
        /// </summary>
        const string DurationCondition = "@Definitions['http.server.request.duration'].kind = 'histogram' and @Definitions['http.server.request.duration'].unit = 's'";

        /// <summary>
        /// A shared view as Seq might return it, with one pinned metric.
        /// </summary>
        static ViewEntity Existing() => new()
        {
            Id = "view-1",
            Title = "HTTP",
            GroupKeyExpressions = ["service.name"],
            Filters = [new DescriptiveFilterPart { Filter = "Environment = 'production'", FilterNonStrict = "production" }],
            DimensionFilters = [new DimensionFilterPart { Accessor = "http.response.status_code", Operator = DimensionFilterOperator.Include, Value = 500L }],
            PinnedMetrics =
            [
                new StandaloneMetricPart
                {
                    Metric = new MetricPart { Accessor = "http.server.request.duration", Name = "http.server.request.duration", Kind = "histogram", Unit = "s", GroupKey = [], Condition = DurationCondition },
                    GroupKeyExpressions = [],
                    ShowZero = true,
                    AggregationPreference = MetricAggregationPreference.Percentiles,
                    DisplayExpressionFilters = [],
                    DisplayGroupKeyExpressions = ["http.route"],
                    DisplayDimensionFilters = [],
                },
            ],
        };

        /// <summary>
        /// A conf matching the view Seq has, leaving out what Seq fills in, reports no change.
        /// </summary>
        [TestMethod]
        public void MatchingConfChangesNothing()
        {
            var conf = new V1MetricsViewConf
            {
                Title = "HTTP",
                GroupKeyExpressions = ["service.name"],
                Filters = [new V1DescriptiveFilter { Filter = "Environment = 'production'" }],
                DimensionFilters = [new V1MetricsDimensionFilter { Accessor = "http.response.status_code", Value = 500 }],
                PinnedMetrics = [new V1MetricsViewPinnedMetric { Metric = new() { Accessor = "http.server.request.duration" }, ShowZero = true, DisplayGroupKeyExpressions = ["http.route"] }],
            };
            Assert.IsFalse(V1MetricsViewController.ApplyToApi(Existing(), conf));
        }

        /// <summary>
        /// A pinned metric keeps what the conf leaves out, and the condition Seq derived, while its kind and unit stay
        /// the same; another unit drops the condition for Seq to derive again.
        /// </summary>
        [TestMethod]
        public void PinnedMetricKeepsWhatTheConfLeavesOut()
        {
            var view = Existing();
            var conf = new V1MetricsViewConf { PinnedMetrics = [new V1MetricsViewPinnedMetric { Metric = new() { Accessor = "http.server.request.duration" }, UseLogarithmicScale = true }] };
            Assert.IsTrue(V1MetricsViewController.ApplyToApi(view, conf));
            var pinned = view.PinnedMetrics[0];
            Assert.IsTrue(pinned.UseLogarithmicScale);
            Assert.IsTrue(pinned.ShowZero);
            Assert.AreEqual(MetricAggregationPreference.Percentiles, pinned.AggregationPreference);
            Assert.AreEqual(DurationCondition, pinned.Metric.Condition);

            var other = new V1MetricsViewConf { PinnedMetrics = [new V1MetricsViewPinnedMetric { Metric = new() { Accessor = "http.server.request.duration", Unit = "ms" } }] };
            Assert.IsTrue(V1MetricsViewController.ApplyToApi(view, other));
            Assert.AreEqual("ms", view.PinnedMetrics[0].Metric.Unit);
            Assert.AreEqual("histogram", view.PinnedMetrics[0].Metric.Kind);
            Assert.IsNull(view.PinnedMetrics[0].Metric.Condition);
        }

        /// <summary>
        /// A new pinned metric is named after its accessor and has Seq's defaults for what the conf leaves out, and a
        /// reordered one keeps its values.
        /// </summary>
        [TestMethod]
        public void NewAndReorderedPinnedMetrics()
        {
            var view = Existing();
            var conf = new V1MetricsViewConf
            {
                PinnedMetrics =
                [
                    new V1MetricsViewPinnedMetric { Metric = new() { Accessor = "process.cpu.time", Kind = "sum", Unit = "s" }, AggregationPreference = V1MetricAggregationPreference.Sum },
                    new V1MetricsViewPinnedMetric { Metric = new() { Accessor = "http.server.request.duration" } },
                ],
            };
            Assert.IsTrue(V1MetricsViewController.ApplyToApi(view, conf));
            Assert.AreEqual("process.cpu.time", view.PinnedMetrics[0].Metric.Name);
            Assert.IsNull(view.PinnedMetrics[0].Metric.Condition);
            Assert.IsFalse(view.PinnedMetrics[0].ShowZero);
            Assert.AreEqual(MetricAggregationPreference.Sum, view.PinnedMetrics[0].AggregationPreference);
            Assert.AreEqual(DurationCondition, view.PinnedMetrics[1].Metric.Condition);
            Assert.AreEqual("http.route", view.PinnedMetrics[1].DisplayGroupKeyExpressions[0]);
        }

        /// <summary>
        /// A dimension filter's value is sent as a number when it is all digits, and as a string otherwise; <c>Has</c>
        /// sends none; status shows the values back as given.
        /// </summary>
        [TestMethod]
        public void DimensionFilterValues()
        {
            Assert.AreEqual(500L, V1MetricsViewController.ToApi((IntOrString)"500"));
            Assert.AreEqual("GET", V1MetricsViewController.ToApi((IntOrString)"GET"));
            Assert.IsNull(V1MetricsViewController.ToApi(null));
            Assert.AreEqual("500", V1MetricsViewController.ToInfo(500L)?.Value);
            Assert.AreEqual("GET", V1MetricsViewController.ToInfo("GET")?.Value);
            Assert.AreEqual("true", V1MetricsViewController.ToInfo(true)?.Value);

            var view = Existing();
            var conf = new V1MetricsViewConf { DimensionFilters = [new V1MetricsDimensionFilter { Accessor = "http.method", Operator = V1MetricsDimensionFilterOperator.Has, Value = "ignored" }] };
            Assert.IsTrue(V1MetricsViewController.ApplyToApi(view, conf));
            Assert.AreEqual(DimensionFilterOperator.Has, view.DimensionFilters[0].Operator);
            Assert.IsNull(view.DimensionFilters[0].Value);

            var info = V1MetricsViewController.ToInfo(view);
            Assert.AreEqual(V1MetricsDimensionFilterOperator.Has, info.DimensionFilters![0].Operator);
            Assert.AreEqual(V1MetricAggregationPreference.Percentiles, info.PinnedMetrics![0].AggregationPreference);
        }

        /// <summary>
        /// The title, description and protection are applied, and an empty list clears Seq's.
        /// </summary>
        [TestMethod]
        public void FieldsAreApplied()
        {
            var view = Existing();
            Assert.IsTrue(V1MetricsViewController.ApplyToApi(view, new V1MetricsViewConf { Title = "Web", Description = "d", Protected = true, GroupKeyExpressions = [], PinnedMetrics = [] }));
            Assert.AreEqual("Web", view.Title);
            Assert.AreEqual("d", view.Description);
            Assert.IsTrue(view.IsProtected);
            Assert.AreEqual(0, view.GroupKeyExpressions.Count);
            Assert.AreEqual(0, view.PinnedMetrics.Count);
            Assert.AreEqual(1, view.Filters.Count);
        }

        /// <summary>
        /// A pinned metric without an accessor, a dimension filter without one, or a filter without an expression is
        /// refused.
        /// </summary>
        [TestMethod]
        public void InvalidConfIsRefused()
        {
            Assert.IsNull(new V1MetricsViewConf { Title = "HTTP", PinnedMetrics = [new() { Metric = new() { Accessor = "a" } }] }.Validate());
            Assert.IsNotNull(new V1MetricsViewConf { PinnedMetrics = [new() { Metric = new() }] }.Validate());
            Assert.IsNotNull(new V1MetricsViewConf { PinnedMetrics = [new() { Metric = new() { Accessor = "a" }, DisplayDimensionFilters = [new()] }] }.Validate());
            Assert.IsNotNull(new V1MetricsViewConf { DimensionFilters = [new() { Value = "GET" }] }.Validate());
            Assert.IsNotNull(new V1MetricsViewConf { Filters = [new() { Description = "no filter" }] }.Validate());
            Assert.IsNotNull(new V1MetricsViewConf { GroupKeyExpressions = [""] }.Validate());
        }

    }

}
