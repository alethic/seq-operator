using System.Collections.Generic;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.Dashboards
{

    /// <summary>
    /// The dashboard settings the operator writes to Seq. A field left out is not changed in Seq. A list that is set
    /// replaces the list in Seq; an empty list clears it.
    /// </summary>
    public class V1DashboardConf
    {

        /// <summary>
        /// A friendly, human-readable title for the dashboard.
        /// </summary>
        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Title { get; set; }

        /// <summary>
        /// If <c>true</c>, the dashboard can only be modified by users with the Project permission.
        /// </summary>
        [JsonPropertyName("protected")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Protected { get; set; }

        /// <summary>
        /// The signals limiting the events every chart on the dashboard considers. <c>{}</c> means no signals.
        /// </summary>
        [JsonPropertyName("signalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SignalExpression? SignalExpression { get; set; }

        /// <summary>
        /// The charts on the dashboard, in order. Each takes the place of the chart Seq has with the same title, and
        /// keeps its ID and whatever it leaves out.
        /// </summary>
        [JsonPropertyName("charts")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1DashboardChart>? Charts { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the configuration, or <c>null</c> if there is none. Checks
        /// only what can be checked without Kubernetes or Seq.
        /// </summary>
        /// <returns></returns>
        public string? Validate()
        {
            if (Title is not null && string.IsNullOrWhiteSpace(Title))
                return "title cannot be empty";

            if (SignalExpression?.Validate("signalExpression") is string signalMessage)
                return signalMessage;

            if (Charts is not null)
            {
                for (var i = 0; i < Charts.Count; i++)
                {
                    if (Charts[i] is not { } chart)
                        return $"charts[{i}] is empty";

                    if (chart.Validate($"charts[{i}]") is string chartMessage)
                        return chartMessage;
                }
            }

            return null;
        }

        /// <summary>
        /// Returns every signal reference in the configuration, by name or by ID, in the dashboard's, its charts' and
        /// their queries' signal expressions.
        /// </summary>
        /// <returns></returns>
        public IEnumerable<V1EntityReference> SignalReferences()
        {
            if (SignalExpression is { } expression)
                foreach (var reference in expression.References())
                    yield return reference;

            foreach (var chart in Charts ?? [])
            {
                if (chart?.SignalExpression is { } chartExpression)
                    foreach (var reference in chartExpression.References())
                        yield return reference;

                foreach (var query in chart?.Queries ?? [])
                    if (query?.SignalExpression is { } queryExpression)
                        foreach (var reference in queryExpression.References())
                            yield return reference;
            }
        }

    }

}
