using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;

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
        /// <paramref name="toKind"/> named <paramref name="toName"/>.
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
                (grant.Spec?.From ?? []).Any(i => i is not null && i.Namespace == fromNamespace && (string.IsNullOrEmpty(i.Kind) || i.Kind == fromKind)) &&
                (grant.Spec?.To ?? []).Any(i => i is not null && i.Kind == toKind && (string.IsNullOrEmpty(i.Name) || i.Name == toName)));
        }

        /// <summary>
        /// Resolves <paramref name="reference"/>, held by <paramref name="entity"/>, to the ID of the object in Seq: the
        /// ID it gives, or that of the object the resource it names created in Seq.
        /// </summary>
        /// <remarks>
        /// A name in another namespace needs a ReferenceGrant there, checked before the resource is looked up, so that
        /// the answer is the same whether or not it exists. An ID needs one where the object it names is managed by
        /// resources of the same Seq instance only in other namespaces, in one of their namespaces. An ID no resource
        /// manages, such as that of an object created in Seq by hand, needs none. A resource named must belong to the
        /// same Seq instance; one that does not exist, has not been created in Seq yet, or is not granted, is retried.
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
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        internal static async Task<string> ResolveIdAsync<TTarget>(IKubernetesClient kube, V1Instance instance, IKubernetesObject<V1ObjectMeta> entity, string entityKind, string kind, V1EntityReference reference, Func<TTarget, V1InstanceReference?> instanceRefOf, Func<TTarget, string?> idOf, CancellationToken cancellationToken)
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
                // object another namespace manages does not get around its ReferenceGrants
                var owners = (await kube.ListAsync<TTarget>(cancellationToken: cancellationToken))
                    .Where(i => idOf(i) == referenceId && IsSameInstance(i))
                    .ToList();
                if (owners.Count == 0 || owners.Any(i => i.Namespace() == entityNamespace))
                    return referenceId;

                foreach (var ownerNamespace in owners.Select(i => i.Namespace()).Distinct())
                {
                    var grants = await kube.ListAsync<V1ReferenceGrant>(ownerNamespace, cancellationToken: cancellationToken);
                    if (owners.Any(i => i.Namespace() == ownerNamespace && IsGranted(grants, entityNamespace, entityKind, kind, i.Name())))
                        return referenceId;
                }

                throw new RetryException($"{self} references {kind} {referenceId}, which is managed in namespace {string.Join(", ", owners.Select(i => i.Namespace()).Distinct().Order(StringComparer.Ordinal))}. A ReferenceGrant there must let {entityKind} resources in {entityNamespace} reference it.");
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

    }

}
