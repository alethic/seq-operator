using System.Collections.Generic;
using System.Text.Json.Serialization;

using k8s.Models;

namespace Alethic.Seq.Operator.MetricsViews
{

    /// <summary>
    /// A filter on a metric dimension: a property, label, scope or resource attribute of the samples.
    /// </summary>
    public class V1MetricsDimensionFilter
    {

        /// <summary>
        /// The dimension, as an accessor such as <c>http.route</c> or <c>@Resource.service.name</c>. Required.
        /// </summary>
        [JsonPropertyName("accessor")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Accessor { get; set; }

        /// <summary>
        /// How the filter applies to the dimension: <c>Include</c>, the default, <c>Exclude</c> or <c>Has</c>.
        /// </summary>
        [JsonPropertyName("operator")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1MetricsDimensionFilterOperator? Operator { get; set; }

        /// <summary>
        /// The value samples are included or excluded by, sent to Seq as it is written: an integer, such as <c>500</c>,
        /// for a numeric dimension, and a string, such as <c>GET</c> or <c>"500"</c>, for a text one. Required with
        /// <c>Include</c> and <c>Exclude</c>; not used with <c>Has</c>. Set an integer in code with
        /// <see cref="V1MetricsDimensionValue.Integer"/>.
        /// </summary>
        [JsonPropertyName("value")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        [JsonConverter(typeof(V1MetricsDimensionValue.JsonConverter))]
        public IntOrString? Value { get; set; }

        /// <summary>
        /// Returns a description of the first problem with a list of filters, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="filters"></param>
        /// <param name="path">Where the list is in the spec, for the message.</param>
        /// <returns></returns>
        internal static string? Validate(IList<V1MetricsDimensionFilter>? filters, string path)
        {
            if (filters is null)
                return null;

            for (var i = 0; i < filters.Count; i++)
            {
                if (filters[i] is not { } filter)
                    return $"{path}[{i}] is empty";

                if (string.IsNullOrWhiteSpace(filter.Accessor))
                    return $"{path}[{i}].accessor is required";

                if (filter.Operator != V1MetricsDimensionFilterOperator.Has && filter.Value?.Value is null)
                    return $"{path}[{i}].value is required unless operator is Has";
            }

            return null;
        }

    }

}
