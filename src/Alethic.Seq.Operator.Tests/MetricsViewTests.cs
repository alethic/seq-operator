using System.Linq;

using Alethic.Seq.Operator.MetricsViews;
using Alethic.Seq.Operator.Shared;

using k8s;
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
        const string DurationCondition = "@Definitions['http.server.request.duration'].kind = 'Histogram' and @Definitions['http.server.request.duration'].unit = 's'";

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
                    Metric = new MetricPart { Accessor = "http.server.request.duration", Name = "http.server.request.duration", Kind = "Histogram", Unit = "s", GroupKey = [], Condition = DurationCondition },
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
                DimensionFilters = [new V1MetricsDimensionFilter { Accessor = "http.response.status_code", Value = V1MetricsDimensionValue.Integer(500) }],
                PinnedMetrics = [new V1MetricsViewPinnedMetric { Metric = new() { Accessor = "http.server.request.duration", Kind = "histogram" }, ShowZero = true, DisplayGroupKeyExpressions = ["http.route"] }],
            };
            Assert.IsNull(conf.Validate());
            Assert.IsFalse(V1MetricsViewController.ApplyToApi(Existing(), conf));

            // Seq leaves out a name that is the accessor
            var unnamed = Existing();
            unnamed.PinnedMetrics[0].Metric.Name = null;
            Assert.IsFalse(V1MetricsViewController.ApplyToApi(unnamed, conf));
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
            Assert.AreEqual("Histogram", view.PinnedMetrics[0].Metric.Kind);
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
            Assert.AreEqual("Sum", view.PinnedMetrics[0].Metric.Kind);
            Assert.IsNull(view.PinnedMetrics[0].Metric.Condition);
            Assert.IsFalse(view.PinnedMetrics[0].ShowZero);
            Assert.AreEqual(MetricAggregationPreference.Sum, view.PinnedMetrics[0].AggregationPreference);
            Assert.AreEqual(DurationCondition, view.PinnedMetrics[1].Metric.Condition);
            Assert.AreEqual("http.route", view.PinnedMetrics[1].DisplayGroupKeyExpressions[0]);
        }

        /// <summary>
        /// A pinned metric whose group key expressions or non-grouping condition change, with the same kind and unit,
        /// drops the condition and group key Seq worked out for it, so that Seq works them out again.
        /// </summary>
        [TestMethod]
        public void PinnedMetricConditionFollowsItsGrouping()
        {
            var view = Existing();
            var grouped = new V1MetricsViewConf { PinnedMetrics = [new V1MetricsViewPinnedMetric { Metric = new() { Accessor = "http.server.request.duration", Kind = "Histogram" }, GroupKeyExpressions = ["service.name"] }] };
            Assert.IsTrue(V1MetricsViewController.ApplyToApi(view, grouped));
            Assert.IsNull(view.PinnedMetrics[0].Metric.Condition);
            Assert.AreEqual(0, view.PinnedMetrics[0].Metric.GroupKey.Count);

            view = Existing();
            var narrowed = new V1MetricsViewConf { PinnedMetrics = [new V1MetricsViewPinnedMetric { Metric = new() { Accessor = "http.server.request.duration", Kind = "Histogram" }, NonGroupingCondition = "service.name = 'api'" }] };
            Assert.IsTrue(V1MetricsViewController.ApplyToApi(view, narrowed));
            Assert.IsNull(view.PinnedMetrics[0].Metric.Condition);
        }

        /// <summary>
        /// The three kinds Seq has are written as Seq writes them, in whatever case they're given; others are left
        /// alone.
        /// </summary>
        [TestMethod]
        public void KindsAreWrittenAsSeqWritesThem()
        {
            Assert.AreEqual("Histogram", V1MetricsViewController.ToApiKind("histogram"));
            Assert.AreEqual("Sum", V1MetricsViewController.ToApiKind("SUM"));
            Assert.AreEqual("Gauge", V1MetricsViewController.ToApiKind("Gauge"));
            Assert.AreEqual("Summary", V1MetricsViewController.ToApiKind("Summary"));
            Assert.IsNull(V1MetricsViewController.ToApiKind(null));
        }

        /// <summary>
        /// A dimension filter's value is read as it is written, an integer or a string, and sent to Seq the same way: a
        /// string stays a string, digits and all; <c>Has</c> sends none; status shows the values back as given.
        /// </summary>
        [TestMethod]
        public void DimensionFilterValues()
        {
            var read = KubernetesJson.Deserialize<V1MetricsViewConf>("""{"dimensionFilters":[{"accessor":"a","value":500},{"accessor":"b","value":"500"},{"accessor":"c","value":"02134"},{"accessor":"d","value":"GET"}]}""");
            var values = read.DimensionFilters!.Select(i => V1MetricsViewController.ToApi(i.Value)).ToArray();
            CollectionAssert.AreEqual(new object[] { 500L, "500", "02134", "GET" }, values);
            Assert.IsNull(V1MetricsViewController.ToApi(null));
            StringAssert.Contains(KubernetesJson.Serialize(read), "\"value\":500}");
            StringAssert.Contains(KubernetesJson.Serialize(read), "\"value\":\"500\"");

            Assert.AreEqual("500", KubernetesJson.Serialize(new V1MetricsDimensionFilter { Value = V1MetricsViewController.ToInfo(500L) }).Split(':')[1].TrimEnd('}'));
            Assert.AreEqual("\"500\"", KubernetesJson.Serialize(new V1MetricsDimensionFilter { Value = V1MetricsViewController.ToInfo("500") }).Split(':')[1].TrimEnd('}'));
            Assert.AreEqual("true", V1MetricsViewController.ToInfo(true)?.Value);

            // a string filter on digits, as Seq has it, is left as it is, and a number replaces it
            var strings = Existing();
            strings.DimensionFilters[0].Value = "500";
            Assert.IsFalse(V1MetricsViewController.ApplyToApi(strings, new V1MetricsViewConf { DimensionFilters = [new V1MetricsDimensionFilter { Accessor = "http.response.status_code", Value = "500" }] }));
            Assert.IsTrue(V1MetricsViewController.ApplyToApi(strings, new V1MetricsViewConf { DimensionFilters = [new V1MetricsDimensionFilter { Accessor = "http.response.status_code", Value = V1MetricsDimensionValue.Integer(500) }] }));
            Assert.AreEqual(500L, strings.DimensionFilters[0].Value);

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
        /// A pinned metric without an accessor or kind, a dimension filter without an accessor, or without a value
        /// unless it is <c>Has</c>, or with a value that is not a plain value, or a filter without an expression is
        /// refused.
        /// </summary>
        [TestMethod]
        public void InvalidConfIsRefused()
        {
            Assert.IsNull(new V1MetricsViewConf { Title = "HTTP", PinnedMetrics = [new() { Metric = new() { Accessor = "a", Kind = "Sum" } }] }.Validate());
            Assert.IsNotNull(new V1MetricsViewConf { PinnedMetrics = [new() { Metric = new() }] }.Validate());
            Assert.AreEqual("pinnedMetrics[0].metric.kind is required", new V1MetricsViewConf { PinnedMetrics = [new() { Metric = new() { Accessor = "a" } }] }.Validate());
            Assert.IsNotNull(new V1MetricsViewConf { PinnedMetrics = [new() { Metric = new() { Accessor = "a", Kind = "Sum" }, DisplayDimensionFilters = [new()] }] }.Validate());
            Assert.AreEqual("dimensionFilters[0].value is required unless operator is Has", new V1MetricsViewConf { DimensionFilters = [new() { Accessor = "http.route" }] }.Validate());
            Assert.IsNotNull(new V1MetricsViewConf { DimensionFilters = [new() { Accessor = "http.route", Operator = V1MetricsDimensionFilterOperator.Exclude }] }.Validate());
            Assert.IsNull(new V1MetricsViewConf { DimensionFilters = [new() { Accessor = "http.route", Operator = V1MetricsDimensionFilterOperator.Has }] }.Validate());

            Assert.IsNotNull(new V1MetricsViewConf { DimensionFilters = [new() { Value = "GET" }] }.Validate());
            Assert.IsNotNull(new V1MetricsViewConf { Filters = [new() { Description = "no filter" }] }.Validate());
            Assert.IsNotNull(new V1MetricsViewConf { GroupKeyExpressions = [""] }.Validate());
        }

    }

}
