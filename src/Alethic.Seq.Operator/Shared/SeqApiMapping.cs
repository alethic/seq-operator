using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Alethic.Seq.Operator.ApiKey;

using Seq.Api.Model.Inputs;
using Seq.Api.Model.Shared;

namespace Alethic.Seq.Operator.Shared
{

    /// <summary>
    /// Translations between the spec and Seq's API shared by more than one kind of resource.
    /// </summary>
    public static class SeqApiMapping
    {

        /// <summary>
        /// Translates a <see cref="global::Seq.Api.Model.LogEvents.LogEventLevel"/> to a <see cref="V1LogEventLevel"/>.
        /// </summary>
        /// <param name="level"></param>
        /// <returns></returns>
        public static V1LogEventLevel ToInfo(global::Seq.Api.Model.LogEvents.LogEventLevel level) => level switch
        {
            global::Seq.Api.Model.LogEvents.LogEventLevel.Verbose => V1LogEventLevel.Verbose,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Debug => V1LogEventLevel.Debug,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Information => V1LogEventLevel.Information,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Warning => V1LogEventLevel.Warning,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Error => V1LogEventLevel.Error,
            global::Seq.Api.Model.LogEvents.LogEventLevel.Fatal => V1LogEventLevel.Fatal,
            _ => throw new NotImplementedException(),
        };

        /// <summary>
        /// Translates a <see cref="V1LogEventLevel"/> to a <see cref="global::Seq.Api.Model.LogEvents.LogEventLevel"/>.
        /// </summary>
        /// <param name="level"></param>
        /// <returns></returns>
        public static global::Seq.Api.Model.LogEvents.LogEventLevel ToApi(V1LogEventLevel level) => level switch
        {
            V1LogEventLevel.Verbose => global::Seq.Api.Model.LogEvents.LogEventLevel.Verbose,
            V1LogEventLevel.Debug => global::Seq.Api.Model.LogEvents.LogEventLevel.Debug,
            V1LogEventLevel.Information => global::Seq.Api.Model.LogEvents.LogEventLevel.Information,
            V1LogEventLevel.Warning => global::Seq.Api.Model.LogEvents.LogEventLevel.Warning,
            V1LogEventLevel.Error => global::Seq.Api.Model.LogEvents.LogEventLevel.Error,
            V1LogEventLevel.Fatal => global::Seq.Api.Model.LogEvents.LogEventLevel.Fatal,
            _ => throw new NotImplementedException(),
        };

        /// <summary>
        /// Translates event properties to a dictionary, keeping the first of any properties with the same name.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static Dictionary<string, string?> ToDictionary(IEnumerable<EventPropertyPart> source)
        {
            return source.GroupBy(i => i.Name).ToDictionary(i => i.Key, i => Convert.ToString(i.First().Value, CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Translates the input settings of an API key or app instance to how status shows them.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static V1ApiKeyInputSettings ToInfo(InputSettingsPart source) => new V1ApiKeyInputSettings()
        {
            AppliedProperties = ToDictionary(source.AppliedProperties),
            Filter = source.Filter is { } filter ? V1DescriptiveFilter.FromApi(filter) : null,
            UseServerTimestamps = source.UseServerTimestamps,
            MinimumLevel = source.MinimumLevel is { } level ? ToInfo(level) : null,
        };

        /// <summary>
        /// Applies input settings to those of an API key or app instance, and returns whether anything changed. Fields
        /// the source leaves out are left as they are; applied properties, when set, replace those Seq has.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="source"></param>
        /// <returns></returns>
        public static bool ApplyToApi(InputSettingsPart target, V1ApiKeyInputSettings source)
        {
            var changed = false;

            if (source.AppliedProperties is { } appliedProperties)
            {
                var actual = ToDictionary(target.AppliedProperties);
                if (actual.Count != appliedProperties.Count || appliedProperties.Any(i => actual.TryGetValue(i.Key, out var value) == false || value != i.Value))
                {
                    target.AppliedProperties.Clear();
                    foreach (var kvp in appliedProperties)
                        target.AppliedProperties.Add(new EventPropertyPart(kvp.Key, kvp.Value));

                    changed = true;
                }
            }

            if (source.Filter is not null)
            {
                target.Filter ??= new DescriptiveFilterPart();
                changed |= ApplyToApi(target.Filter, source.Filter);
            }

            if (source.UseServerTimestamps is bool useServerTimestamps && target.UseServerTimestamps != useServerTimestamps)
            {
                target.UseServerTimestamps = useServerTimestamps;
                changed = true;
            }

            if (source.MinimumLevel is V1LogEventLevel minimumLevel && target.MinimumLevel != ToApi(minimumLevel))
            {
                target.MinimumLevel = ToApi(minimumLevel);
                changed = true;
            }

            return changed;
        }

        /// <summary>
        /// Applies a filter, and returns whether anything changed. Fields the source leaves out are left as they are.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="source"></param>
        /// <returns></returns>
        public static bool ApplyToApi(DescriptiveFilterPart target, V1DescriptiveFilter source)
        {
            var changed = false;

            if (source.DescriptionIsExcluded is bool descriptionIsExcluded && target.DescriptionIsExcluded != descriptionIsExcluded)
            {
                target.DescriptionIsExcluded = descriptionIsExcluded;
                changed = true;
            }

            if (source.Description is string description && target.Description != description)
            {
                target.Description = description;
                changed = true;
            }

            if (source.Filter is string filter && target.Filter != filter)
            {
                target.Filter = filter;
                changed = true;
            }

            if (source.FilterNonStrict is string filterNonStrict && target.FilterNonStrict != filterNonStrict)
            {
                target.FilterNonStrict = filterNonStrict;
                changed = true;
            }

            return changed;
        }

    }

}
