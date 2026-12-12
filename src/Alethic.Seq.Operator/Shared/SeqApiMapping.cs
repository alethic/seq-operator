using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Alethic.Seq.Operator.AppInstances;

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
        /// Translates a <see cref="DataSource"/> to a <see cref="V1DataSource"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static V1DataSource ToInfo(DataSource source) => source switch
        {
            DataSource.Stream => V1DataSource.Stream,
            DataSource.Series => V1DataSource.Series,
            _ => throw new NotImplementedException(),
        };

        /// <summary>
        /// Translates a <see cref="V1DataSource"/> to a <see cref="DataSource"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static DataSource ToApi(V1DataSource source) => source switch
        {
            V1DataSource.Stream => DataSource.Stream,
            V1DataSource.Series => DataSource.Series,
            _ => throw new NotImplementedException(),
        };

        /// <summary>
        /// Translates the input settings of an app instance to how status shows them.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static V1AppInstanceInputSettings ToInfo(InputSettingsPart source) => new V1AppInstanceInputSettings()
        {
            AppliedProperties = EventPropertyValues.ToDictionary(source.AppliedProperties),
            Filter = source.Filter is { } filter ? V1DescriptiveFilter.FromApi(filter) : null,
            UseServerTimestamps = source.UseServerTimestamps,
            MinimumLevel = source.MinimumLevel is { } level ? ToInfo(level) : null,
        };

        /// <summary>
        /// Applies input settings to those of an app instance, and returns whether anything changed. Fields
        /// the source leaves out are left as they are; applied properties, when set, replace those Seq has.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="source"></param>
        /// <returns></returns>
        public static bool ApplyToApi(InputSettingsPart target, V1AppInstanceInputSettings source)
        {
            var changed = false;

            if (source.AppliedProperties is { } appliedProperties && EventPropertyValues.AreEqual(EventPropertyValues.ToDictionary(target.AppliedProperties), appliedProperties) == false)
            {
                target.AppliedProperties = EventPropertyValues.ToApi(appliedProperties);
                changed = true;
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
        /// Applies a filter, and returns whether anything changed. Fields the source leaves out are left as they are,
        /// except the text the filter was typed as, which is cleared when the filter changes and the source gives none:
        /// Seq would otherwise show the old text for the new filter, as a list of filters does.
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

                if (source.FilterNonStrict is null && target.FilterNonStrict is not null)
                    target.FilterNonStrict = null;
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
