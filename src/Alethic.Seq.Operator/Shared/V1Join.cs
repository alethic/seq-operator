using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

using Seq.Api.Model.Shared;

namespace Alethic.Seq.Operator.Shared
{

    /// <summary>
    /// A join in a query's <c>from</c> clause, such as a lateral join to <c>unnest(@Resource)</c>.
    /// </summary>
    public class V1Join
    {

        /// <summary>
        /// The kind of join. In a spec, <c>Lateral</c>, the only kind Seq has, if not set. In status, not set for a kind
        /// this schema does not know.
        /// </summary>
        [JsonPropertyName("kind")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1JoinKind? Kind { get; set; }

        /// <summary>
        /// The set function call joined to, such as <c>unnest(@Resource)</c>. Required.
        /// </summary>
        [JsonPropertyName("setFunctionCall")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SetFunctionCall { get; set; }

        /// <summary>
        /// The name the rows of the set function call go by in the rest of the query. Required.
        /// </summary>
        [JsonPropertyName("alias")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Alias { get; set; }

        /// <summary>
        /// Returns a description of the first problem with a list of joins, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="joins"></param>
        /// <param name="path">Where the list is in the spec, for the message.</param>
        /// <returns></returns>
        internal static string? Validate(IList<V1Join>? joins, string path)
        {
            if (joins is null)
                return null;

            for (var i = 0; i < joins.Count; i++)
            {
                if (joins[i] is not { } join)
                    return $"{path}[{i}] is empty";

                if (string.IsNullOrWhiteSpace(join.SetFunctionCall))
                    return $"{path}[{i}].setFunctionCall is required";

                if (string.IsNullOrWhiteSpace(join.Alias))
                    return $"{path}[{i}].alias is required";
            }

            return null;
        }

        /// <summary>
        /// Builds the join Seq uses, trimmed as Seq stores it, so that it compares equal to what Seq returns.
        /// </summary>
        /// <returns></returns>
        internal JoinPart ToApi() => new JoinPart()
        {
            Kind = ToApi(Kind ?? V1JoinKind.Lateral),
            SetFunctionCall = SetFunctionCall?.Trim(),
            Alias = Alias?.Trim(),
        };

        /// <summary>
        /// Translates a join Seq has to the form status shows. A kind this schema does not know is left out.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        internal static V1Join ToInfo(JoinPart source) => new V1Join()
        {
            Kind = source.Kind == JoinKind.Lateral ? V1JoinKind.Lateral : null,
            SetFunctionCall = source.SetFunctionCall,
            Alias = source.Alias,
        };

        /// <summary>
        /// Returns whether two lists of joins Seq uses are the same.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        internal static bool AreEqual(IReadOnlyList<JoinPart>? a, IReadOnlyList<JoinPart>? b)
        {
            a ??= [];
            b ??= [];

            return a.Count == b.Count && a.Zip(b).All(i => i.First.Kind == i.Second.Kind && i.First.SetFunctionCall == i.Second.SetFunctionCall && i.First.Alias == i.Second.Alias);
        }

        /// <summary>
        /// Translates a <see cref="V1JoinKind"/> to a <see cref="JoinKind"/>.
        /// </summary>
        /// <param name="kind"></param>
        /// <returns></returns>
        static JoinKind ToApi(V1JoinKind kind) => kind switch
        {
            V1JoinKind.Lateral => JoinKind.Lateral,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

    }

}
