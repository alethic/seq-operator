using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Options;
using Alethic.Seq.Operator.Shared;

using k8s.Models;

using KubeOps.Abstractions.Rbac;
using KubeOps.Abstractions.Reconciliation.Controller;
using KubeOps.KubernetesClient;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Seq.Api;
using Seq.Api.Client;
using Seq.Api.Model.Shared;
using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.Signals
{

    /// <summary>
    /// Reconciles <see cref="V1Signal"/> resources with signals in the Seq instance each one references: creates the
    /// signal, applies the configuration to it, saving it only when something changed, mirrors it in the status, and
    /// deletes it from Seq when the resource is deleted.
    /// </summary>
    [EntityRbac(typeof(V1Instance), Verbs = RbacVerb.List | RbacVerb.Get)]
    [EntityRbac(typeof(V1Signal), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(V1Secret), Verbs = RbacVerb.All)]
    [EntityRbac(typeof(Eventsv1Event), Verbs = RbacVerb.All)]
    public partial class V1SignalController :
        V1InstanceEntityController<V1Signal, V1SignalSpec, V1SignalStatus, V1SignalConf, V1SignalInfo>,
        IEntityController<V1Signal>
    {

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="kube"></param>
        /// <param name="cache"></param>
        /// <param name="lookup"></param>
        /// <param name="options"></param>
        /// <param name="logger"></param>
        public V1SignalController(IKubernetesClient kube, IMemoryCache cache, LookupService lookup, IOptions<OperatorOptions> options, ILogger<V1SignalController> logger) :
            base(kube, cache, lookup, options, logger)
        {

        }

        /// <inheritdoc />
        protected override string EntityTypeName => "Signal";

        /// <inheritdoc />
        protected override Task<bool> CanAttachFromAsync(V1Instance instance, V1Signal entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.Signals?.Attach, cancellationToken);

        /// <inheritdoc />
        protected override Task<bool> CanCreateFromAsync(V1Instance instance, V1Signal entity, CancellationToken cancellationToken) => instance.CheckPermissionAsync(Lookup, entity, false, p => p.Signals?.Create, cancellationToken);

        /// <inheritdoc />
        protected override async Task<string?> FindAsync(V1Signal entity, SeqConnection api, V1SignalSpec spec, string defaultNamespace, CancellationToken cancellationToken)
        {
            return null;
        }

        /// <inheritdoc />
        protected override async Task<V1SignalInfo?> GetAsync(V1Signal entity, SeqConnection api, string id, string defaultNamespace, CancellationToken cancellationToken)
        {
            try
            {
                return ToInfo(await api.Signals.FindAsync(id, cancellationToken: cancellationToken));
            }
            catch (SeqApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <inheritdoc />
        protected override Task<string?> ValidateUpdateAsync(V1Instance instance, V1Signal entity, V1SignalConf? conf, CancellationToken cancellationToken)
        {
            return Task.FromResult(Validate(conf));
        }

        /// <inheritdoc />
        protected override async Task<string> CreateAsync(V1Instance instance, V1Signal entity, SeqConnection api, V1SignalConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} creating Signal in Seq.", EntityTypeName);

            var data = new SignalEntity();
            ApplyToApi(data, conf);
            var self = await api.Signals.AddAsync(data, cancellationToken);

            Logger.LogInformation("{EntityTypeName} successfully created Signal in Seq with id: {Id}", EntityTypeName, self.Id);

            return self.Id;
        }

        /// <inheritdoc />
        protected override async Task UpdateAsync(V1Instance instance, V1Signal entity, SeqConnection api, string id, V1SignalInfo? info, V1SignalConf? conf, string defaultNamespace, CancellationToken cancellationToken)
        {
            var data = await api.Signals.FindAsync(id, cancellationToken: cancellationToken);
            if (ApplyToApi(data, conf))
            {
                Logger.LogInformation("{EntityTypeName} updating Signal in Seq with id: {Id}", EntityTypeName, id);
                await api.Signals.UpdateAsync(data, cancellationToken);
                Logger.LogInformation("{EntityTypeName} successfully updated Signal in Seq with id: {Id}", EntityTypeName, id);
            }
        }

        /// <inheritdoc />
        protected override async Task DeleteAsync(V1Instance instance, SeqConnection api, string id, CancellationToken cancellationToken)
        {
            Logger.LogInformation("{EntityTypeName} deleting Signal from Seq with ID: {Id} (reason: Kubernetes entity deleted)", EntityTypeName, id);
            await api.Signals.RemoveAsync(await api.Signals.FindAsync(id, cancellationToken: cancellationToken), cancellationToken);
            Logger.LogInformation("{EntityTypeName} successfully deleted Signal from Seq with ID: {Id}", EntityTypeName, id);
        }

        /// <summary>
        /// Translates a <see cref="SignalEntity"/> to a <see cref="V1SignalInfo"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        V1SignalInfo ToInfo(SignalEntity source) => new V1SignalInfo()
        {
            Title = source.Title,
            Description = source.Description,
            ExplicitGroupName = source.ExplicitGroupName,
            IsIndexSuppressed = source.IsIndexSuppressed,
            IsProtected = source.IsProtected,
            Grouping = ToInfo(source.Grouping),
            Filters = source.Filters.Select(V1DescriptiveFilter.FromApi).ToList(),
            Columns = source.Columns.Select(ToInfo).ToList(),
        };

        /// <summary>
        /// Transforms the <see cref="global::Seq.Api.Model.Signals.SignalGrouping"/> to a <see cref="V1SignalGrouping"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        V1SignalGrouping ToInfo(global::Seq.Api.Model.Signals.SignalGrouping source) => source switch
        {
            global::Seq.Api.Model.Signals.SignalGrouping.Inferred => V1SignalGrouping.Inferred,
            global::Seq.Api.Model.Signals.SignalGrouping.Explicit => V1SignalGrouping.Explicit,
            global::Seq.Api.Model.Signals.SignalGrouping.None => V1SignalGrouping.None,
            _ => throw new NotImplementedException(),
        };

        /// <summary>
        /// Transforms the <see cref="SignalColumnPart"/> to a <see cref="V1SignalColumn"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        V1SignalColumn ToInfo(SignalColumnPart source) => new V1SignalColumn()
        {
            Expression = source.Expression
        };

        /// <summary>
        /// Applies the configuration to a <see cref="SignalEntity"/> for creating or updating, and returns whether that
        /// changes it. Fields the configuration leaves out are left as they are; <c>filters</c> and <c>columns</c>
        /// replace what Seq has when they are set.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="conf"></param>
        /// <returns></returns>
        internal static bool ApplyToApi(SignalEntity target, V1SignalConf? conf)
        {
            var changed = false;

            if (conf is null)
                return false;

            if (conf.Title is not null && target.Title != conf.Title)
            {
                target.Title = conf.Title;
                changed = true;
            }

            if (conf.Description is not null && target.Description != conf.Description)
            {
                target.Description = conf.Description;
                changed = true;
            }

            if (conf.ExplicitGroupName is not null && target.ExplicitGroupName != conf.ExplicitGroupName)
            {
                target.ExplicitGroupName = conf.ExplicitGroupName;
                changed = true;
            }

            if (conf.IsProtected is not null && target.IsProtected != conf.IsProtected)
            {
                target.IsProtected = (bool)conf.IsProtected;
                changed = true;
            }

            if (conf.Grouping is not null && target.Grouping != ToApi((V1SignalGrouping)conf.Grouping))
            {
                target.Grouping = ToApi((V1SignalGrouping)conf.Grouping);
                changed = true;
            }

            if (conf.Filters is { } filters)
            {
                var desired = ToApi(target.Filters, filters);
                if (desired.Count != target.Filters.Count || desired.Zip(target.Filters).Any(i => AreEqual(i.First, i.Second) == false))
                {
                    target.Filters = desired;
                    changed = true;
                }
            }

            if (conf.Columns is { } columns)
            {
                var desired = columns.Select(i => new SignalColumnPart() { Expression = i.Expression }).ToList();
                if (desired.Count != target.Columns.Count || desired.Zip(target.Columns).Any(i => i.First.Expression != i.Second.Expression))
                {
                    target.Columns = desired;
                    changed = true;
                }
            }

            return changed;
        }

        /// <summary>
        /// Returns why the configuration cannot be applied, or <c>null</c> if it can.
        /// </summary>
        /// <param name="conf"></param>
        /// <returns></returns>
        internal static string? Validate(V1SignalConf? conf)
        {
            // Seq fails with a server error for a filter without one, however it is otherwise written
            if (conf?.Filters is { } filters)
                for (var i = 0; i < filters.Count; i++)
                    if (string.IsNullOrWhiteSpace(filters[i]?.Filter))
                        return $"filters[{i}] has no filter";

            if (conf?.Columns is { } columns)
                for (var i = 0; i < columns.Count; i++)
                    if (string.IsNullOrWhiteSpace(columns[i]?.Expression))
                        return $"columns[{i}] has no expression";

            return null;
        }

        /// <summary>
        /// Builds the filters <paramref name="source"/> asks for. Each takes the place of the filter Seq has with the
        /// same expression: the one in the same position if it has it, or else the first such one not already taken.
        /// The fields the source leaves out keep that filter's values, so reordering filters loses nothing.
        /// </summary>
        /// <param name="target">The filters Seq has.</param>
        /// <param name="source">The filters the configuration gives, each with a filter.</param>
        /// <returns></returns>
        static List<DescriptiveFilterPart> ToApi(IReadOnlyList<DescriptiveFilterPart> target, IList<V1DescriptiveFilter> source)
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
        static bool AreEqual(DescriptiveFilterPart a, DescriptiveFilterPart b)
        {
            return a.Filter == b.Filter
                && a.FilterNonStrict == b.FilterNonStrict
                && a.Description == b.Description
                && a.DescriptionIsExcluded == b.DescriptionIsExcluded;
        }

        /// <summary>
        /// Transforms a <see cref="V1SignalGrouping"/> to a <see cref="global::Seq.Api.Model.Signals.SignalGrouping"/>.
        /// </summary>
        /// <param name="grouping"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        static global::Seq.Api.Model.Signals.SignalGrouping ToApi(V1SignalGrouping grouping)
        {
            return grouping switch
            {
                V1SignalGrouping.Inferred => global::Seq.Api.Model.Signals.SignalGrouping.Inferred,
                V1SignalGrouping.Explicit => global::Seq.Api.Model.Signals.SignalGrouping.Explicit,
                V1SignalGrouping.None => global::Seq.Api.Model.Signals.SignalGrouping.None,
                _ => throw new NotImplementedException(),
            };
        }
    }

}
