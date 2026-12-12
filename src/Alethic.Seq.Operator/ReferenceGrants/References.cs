using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Signals;

using k8s;
using k8s.Models;

using KubeOps.KubernetesClient;

namespace Alethic.Seq.Operator.ReferenceGrants
{

    /// <summary>
    /// Resolves a reference from one resource to another to the ID of the object in Seq, enforcing ReferenceGrants: a
    /// resource may reference one in another namespace only where a ReferenceGrant there allows it.
    /// </summary>
    static class References
    {

        /// <summary>
        /// Returns whether any of <paramref name="grants"/>, the ReferenceGrants in the namespace of the referenced
        /// resource, lets a <paramref name="fromKind"/> in <paramref name="fromNamespace"/> reference the
        /// <paramref name="toKind"/> named <paramref name="toName"/>. Only a kind or name left out matches any: an empty
        /// one matches none.
        /// </summary>
        /// <param name="grants"></param>
        /// <param name="fromNamespace"></param>
        /// <param name="fromKind"></param>
        /// <param name="toKind"></param>
        /// <param name="toName"></param>
        /// <returns></returns>
        internal static bool IsGranted(IEnumerable<V1ReferenceGrant> grants, string fromNamespace, string fromKind, string toKind, string toName)
        {
            return grants.Any(grant =>
                (grant.Spec?.From ?? []).Any(i => i is not null && i.Namespace == fromNamespace && (i.Kind is null || i.Kind == fromKind)) &&
                (grant.Spec?.To ?? []).Any(i => i is not null && i.Kind == toKind && (i.Name is null || i.Name == toName)));
        }

        /// <summary>
        /// Resolves <paramref name="reference"/>, held by <paramref name="entity"/>, to the ID of the object in Seq: the
        /// ID it gives, or that of the object the resource it names created in Seq.
        /// </summary>
        /// <remarks>
        /// A name in another namespace needs a ReferenceGrant there, checked before the resource is looked up, so that
        /// the answer is the same whether or not it exists. An ID needs one where the resources managing the object it
        /// names on the Seq server <paramref name="instance"/> reaches are all in other namespaces, in the namespace of
        /// one of them. A resource manages an ID while its status records that ID on that server and it is not being
        /// deleted. An ID no resource manages, such as that of an object created in Seq by hand, needs none. A resource
        /// named must belong to the same Seq instance; one that does not exist, has not been created in Seq yet, or is
        /// not granted, is retried.
        /// </remarks>
        /// <typeparam name="TTarget">The type of the referenced resource.</typeparam>
        /// <param name="kube"></param>
        /// <param name="instance">The Seq instance of <paramref name="entity"/>.</param>
        /// <param name="entity">The resource holding the reference.</param>
        /// <param name="entityKind">The kind of <paramref name="entity"/>.</param>
        /// <param name="kind">The kind of the referenced resource.</param>
        /// <param name="reference">The reference, valid by <see cref="V1EntityReference.Validate"/>.</param>
        /// <param name="instanceRefOf">Gives the Seq instance of a referenced resource.</param>
        /// <param name="idOf">Gives the Seq ID of a referenced resource.</param>
        /// <param name="serverOf">Gives the Seq server a referenced resource recorded with its ID.</param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        internal static async Task<string> ResolveIdAsync<TTarget>(IKubernetesClient kube, V1Instance instance, IKubernetesObject<V1ObjectMeta> entity, string entityKind, string kind, V1EntityReference reference, Func<TTarget, V1InstanceReference?> instanceRefOf, Func<TTarget, string?> idOf, Func<TTarget, string?> serverOf, CancellationToken cancellationToken)
            where TTarget : IKubernetesObject<V1ObjectMeta>
        {
            var entityNamespace = entity.Namespace();
            var self = $"{entityKind} {entityNamespace}/{entity.Name()}";

            bool IsSameInstance(TTarget target)
            {
                var targetInstanceRef = instanceRefOf(target);
                return targetInstanceRef?.Name == instance.Name() && (targetInstanceRef?.Namespace ?? target.Namespace()) == instance.Namespace();
            }

            if (reference.Id is { Length: > 0 } referenceId)
            {
                // an ID is checked against the resources managing the object it names, so that copying the ID of an
                // object another namespace manages does not get around its ReferenceGrants. The server recorded with
                // the ID is what gives it its meaning: a resource whose status still holds an ID from another server
                // manages nothing here, and one reaching this server through another Instance does. A resource that
                // recorded no server predates the record, and is taken to be on the server its Instance reaches.
                var server = V1SignalController.ServerOf(instance);
                var owners = (await kube.ListAsync<TTarget>(cancellationToken: cancellationToken))
                    .Where(i => i.Metadata?.DeletionTimestamp is null && idOf(i) == referenceId)
                    .Where(i => serverOf(i) is { Length: > 0 } recorded ? recorded == server : IsSameInstance(i))
                    .ToList();
                if (owners.Count == 0 || owners.Any(i => i.Namespace() == entityNamespace))
                    return referenceId;

                foreach (var ownerNamespace in owners.Select(i => i.Namespace()).Distinct())
                {
                    var grants = await kube.ListAsync<V1ReferenceGrant>(ownerNamespace, cancellationToken: cancellationToken);
                    if (owners.Any(i => i.Namespace() == ownerNamespace && IsGranted(grants, entityNamespace, entityKind, kind, i.Name())))
                        return referenceId;
                }

                // which namespaces manage the ID is not given away: that would let any namespace map the IDs of others
                throw new RetryException($"{self} references {kind} {referenceId}, which a resource in another namespace manages. A ReferenceGrant in that namespace must let {entityKind} resources in {entityNamespace} reference it.");
            }

            if (string.IsNullOrWhiteSpace(reference.Name))
                throw new InvalidOperationException($"{self} is invalid: a {kind} reference has no name.");

            var ns = reference.Namespace ?? entityNamespace;

            // checked before the resource is read, so that whether it exists is not given away to a namespace that
            // may not see it
            if (ns != entityNamespace && IsGranted(await kube.ListAsync<V1ReferenceGrant>(ns, cancellationToken: cancellationToken), entityNamespace, entityKind, kind, reference.Name) == false)
                throw new RetryException($"{self} references {kind} {ns}/{reference.Name}, which is in another namespace. A ReferenceGrant in {ns} must let {entityKind} resources in {entityNamespace} reference it.");

            // read past the lookup cache: the ID appears in the status of the resource only once it has been created in Seq
            var target = await kube.GetAsync<TTarget>(reference.Name, ns, cancellationToken: cancellationToken);
            if (target is null)
                throw new RetryException($"{self} references {kind} {ns}/{reference.Name}, which does not exist.");

            // an ID means nothing to any other Seq server
            if (IsSameInstance(target) == false)
            {
                var targetInstanceRef = instanceRefOf(target);
                throw new InvalidOperationException($"{self} is invalid: {kind} {ns}/{reference.Name} belongs to Seq instance {targetInstanceRef?.Namespace ?? target.Namespace()}/{targetInstanceRef?.Name}, not {instance.Namespace()}/{instance.Name()}.");
            }

            if (idOf(target) is not { Length: > 0 } id)
                throw new RetryException($"{self} references {kind} {ns}/{reference.Name}, which has not been created in Seq yet.");

            return id;
        }

        /// <summary>
        /// Resolves every Signal reference in <paramref name="references"/>, by name or by ID, as
        /// <see cref="ResolveIdAsync"/> does, and returns a function giving the Seq ID of each.
        /// </summary>
        /// <param name="kube"></param>
        /// <param name="instance">The Seq instance of <paramref name="entity"/>.</param>
        /// <param name="entity">The resource holding the references.</param>
        /// <param name="entityKind">The kind of <paramref name="entity"/>.</param>
        /// <param name="references">Every Signal reference the resource holds.</param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        internal static async Task<Func<V1EntityReference, string>> ResolveSignalsAsync(IKubernetesClient kube, V1Instance instance, IKubernetesObject<V1ObjectMeta> entity, string entityKind, IEnumerable<V1EntityReference> references, CancellationToken cancellationToken)
        {
            var ns = entity.Namespace();
            var ids = new Dictionary<(string? Id, string Namespace, string Name), string>();

            foreach (var reference in references)
            {
                var key = KeyOf(reference, ns);
                if (ids.ContainsKey(key) == false)
                    ids[key] = await ResolveIdAsync<V1Signal>(kube, instance, entity, entityKind, "Signal", reference, i => i.Spec.InstanceRef, i => i.Status?.Id, i => i.Status?.Server, cancellationToken);
            }

            return reference => ids[KeyOf(reference, ns)];
        }

        /// <summary>
        /// Identifies a reference: by its ID, or by the namespace and name of the resource it gives.
        /// </summary>
        /// <param name="reference"></param>
        /// <param name="defaultNamespace"></param>
        /// <returns></returns>
        static (string? Id, string Namespace, string Name) KeyOf(V1EntityReference reference, string defaultNamespace)
        {
            return reference.Id is { Length: > 0 } id ? (id, "", "") : (null, reference.Namespace ?? defaultNamespace, reference.Name ?? "");
        }

    }

}
