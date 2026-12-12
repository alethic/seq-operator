using System.Collections.Generic;
using System.Linq;

using Seq.Api.Model.Shared;

namespace Alethic.Seq.Operator.Shared
{

    /// <summary>
    /// Applies lists of <see cref="V1DescriptiveFilter"/> to the filters Seq holds, as signals and metrics views have.
    /// </summary>
    static class DescriptiveFilters
    {

        /// <summary>
        /// Builds the filters <paramref name="source"/> asks for. Each takes the place of the filter Seq has with the
        /// same expression: the one in the same position if it has it, or else the first such one not already taken.
        /// The fields the source leaves out keep that filter's values, so reordering filters loses nothing.
        /// </summary>
        /// <param name="target">The filters Seq has.</param>
        /// <param name="source">The filters the configuration gives, each with a filter.</param>
        /// <returns></returns>
        internal static List<DescriptiveFilterPart> ToApi(IReadOnlyList<DescriptiveFilterPart> target, IList<V1DescriptiveFilter> source)
        {
            var taken = new bool[target.Count];
            var matched = new DescriptiveFilterPart?[source.Count];

            for (var i = 0; i < source.Count && i < target.Count; i++)
            {
                if (target[i].Filter == source[i].Filter)
                {
                    matched[i] = target[i];
                    taken[i] = true;
                }
            }

            for (var i = 0; i < source.Count; i++)
            {
                if (matched[i] is not null)
                    continue;

                for (var j = 0; j < target.Count; j++)
                {
                    if (taken[j] == false && target[j].Filter == source[i].Filter)
                    {
                        matched[i] = target[j];
                        taken[j] = true;
                        break;
                    }
                }
            }

            return source.Select((src, i) => new DescriptiveFilterPart()
            {
                Filter = src.Filter,
                FilterNonStrict = src.FilterNonStrict ?? matched[i]?.FilterNonStrict,
                Description = src.Description ?? matched[i]?.Description,
                DescriptionIsExcluded = src.DescriptionIsExcluded ?? matched[i]?.DescriptionIsExcluded ?? false,
            }).ToList();
        }

        /// <summary>
        /// Returns whether two filters are the same.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        internal static bool AreEqual(DescriptiveFilterPart a, DescriptiveFilterPart b)
        {
            return a.Filter == b.Filter
                && a.FilterNonStrict == b.FilterNonStrict
                && a.Description == b.Description
                && a.DescriptionIsExcluded == b.DescriptionIsExcluded;
        }

        /// <summary>
        /// Returns whether two lists of filters are the same, in the same order.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        internal static bool AreEqual(IReadOnlyList<DescriptiveFilterPart>? a, IReadOnlyList<DescriptiveFilterPart>? b)
        {
            a ??= [];
            b ??= [];
            return a.Count == b.Count && a.Zip(b).All(i => AreEqual(i.First, i.Second));
        }

        /// <summary>
        /// Returns <c>null</c> if every filter in <paramref name="filters"/> has a filter expression, or else a
        /// description of the first that does not. Seq fails with a server error for a filter without one.
        /// </summary>
        /// <param name="filters"></param>
        /// <param name="path">Where the list is in the spec, for the message.</param>
        /// <returns></returns>
        internal static string? Validate(IList<V1DescriptiveFilter>? filters, string path)
        {
            if (filters is null)
                return null;

            for (var i = 0; i < filters.Count; i++)
                if (string.IsNullOrWhiteSpace(filters[i]?.Filter))
                    return $"{path}[{i}] has no filter";

            return null;
        }

    }

}
