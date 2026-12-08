using System;
using System.Collections.Generic;
using System.Linq;

using k8s.Models;

using KubeOps.Abstractions.Entities;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Decides who owns a deployed Instance's login Secret.
    /// </summary>
    /// <remarks>
    /// The login Secret holds the only admin password that opens Seq's data volume, and that volume outlives the
    /// Instance: the StatefulSet's volume claim is retained when the StatefulSet is deleted. So the Secret is owned by
    /// the data volume's claim as well as by the Instance, and Kubernetes keeps it until both are gone. An Instance
    /// recreated with the same name then finds the Secret still there, and adopts it rather than generating passwords
    /// the volume would not accept.
    /// </remarks>
    static class LoginSecretOwnership
    {

        /// <summary>
        /// API group of an Instance, as an owner reference's API version names it, whatever the version.
        /// </summary>
        const string InstanceApiGroup = "seq.k8s.datalust.co";

        /// <summary>
        /// Kind of an Instance, as an owner reference names it.
        /// </summary>
        const string InstanceKind = "Instance";

        /// <summary>
        /// API version of a PersistentVolumeClaim, as an owner reference names it.
        /// </summary>
        const string ClaimApiVersion = "v1";

        /// <summary>
        /// Kind of a PersistentVolumeClaim, as an owner reference names it.
        /// </summary>
        const string ClaimKind = "PersistentVolumeClaim";

        /// <summary>
        /// Name of the volume claim template that holds Seq's data.
        /// </summary>
        public const string DataVolumeClaimTemplateName = "seq-data";

        /// <summary>
        /// Name of the StatefulSet that runs Seq for <paramref name="instance"/>.
        /// </summary>
        /// <param name="instance"></param>
        /// <returns></returns>
        public static string StatefulSetName(V1Instance instance) => instance.Name() + "-server";

        /// <summary>
        /// Name of the volume claim the StatefulSet creates for Seq's data. The set runs a single replica, so this is
        /// the claim of ordinal 0.
        /// </summary>
        /// <param name="instance"></param>
        /// <returns></returns>
        public static string DataVolumeClaimName(V1Instance instance) => $"{DataVolumeClaimTemplateName}-{StatefulSetName(instance)}-0";

        /// <summary>
        /// Returns whether <paramref name="reference"/> refers to an Instance, of any version, such as the
        /// <c>v1alpha1</c> references of objects created before v1.
        /// </summary>
        /// <param name="reference"></param>
        /// <returns></returns>
        static bool IsInstanceReference(V1OwnerReference reference) =>
            reference.Kind == InstanceKind && reference.ApiVersion?.StartsWith(InstanceApiGroup + "/", StringComparison.Ordinal) == true;

        /// <summary>
        /// Returns whether <paramref name="reference"/> refers to a PersistentVolumeClaim.
        /// </summary>
        /// <param name="reference"></param>
        /// <returns></returns>
        static bool IsClaimReference(V1OwnerReference reference) =>
            reference.Kind == ClaimKind && reference.ApiVersion == ClaimApiVersion;

        /// <summary>
        /// Returns whether <paramref name="secret"/>, which <paramref name="instance"/> does not own, was created by the
        /// operator for an earlier Instance of the same name, and so holds the credentials for the data volume that
        /// Instance left behind. A Secret supplied by the user carries neither reference, and is never adopted.
        /// </summary>
        /// <param name="secret"></param>
        /// <param name="instance"></param>
        /// <returns></returns>
        public static bool IsAdoptable(V1Secret secret, V1Instance instance)
        {
            if (secret.IsOwnedByEntity(instance))
                return false;

            var claimName = DataVolumeClaimName(instance);
            return secret.Metadata?.OwnerReferences?.Any(i =>
                (IsInstanceReference(i) && i.Name == instance.Name()) ||
                (IsClaimReference(i) && i.Name == claimName)) == true;
        }

        /// <summary>
        /// Sets the owners of <paramref name="secret"/> to <paramref name="instance"/> and, once it exists, the data
        /// volume's claim. References to earlier Instances of the same name, and to earlier claims of the same name,
        /// are removed: those objects are gone, and an earlier Instance's controller reference would otherwise stop
        /// this Instance's being added. Other owner references are left alone. Returns whether anything changed.
        /// </summary>
        /// <param name="secret"></param>
        /// <param name="instance"></param>
        /// <param name="dataVolumeClaim"></param>
        /// <returns></returns>
        public static bool ApplyOwners(V1Secret secret, V1Instance instance, V1PersistentVolumeClaim? dataVolumeClaim)
        {
            var metadata = secret.EnsureMetadata();
            var changed = false;

            var instanceUid = instance.Uid();
            var claimName = DataVolumeClaimName(instance);
            var claimUid = dataVolumeClaim?.Uid();

            var references = new List<V1OwnerReference>(metadata.OwnerReferences ?? []);
            if (references.RemoveAll(i =>
                (IsInstanceReference(i) && i.Name == instance.Name() && i.Uid != instanceUid) ||
                (IsClaimReference(i) && i.Name == claimName && i.Uid != claimUid)) > 0)
                changed = true;

            if (references.Any(i => i.Uid == instanceUid) == false)
            {
                references.Add(instance.MakeOwnerReference());
                changed = true;
            }

            // Not the controller, which the Instance is, and not blocking the claim's deletion: setting that would
            // need permission to update the claim's finalizers, and deleting the volume should never wait on this.
            if (dataVolumeClaim is not null && references.Any(i => i.Uid == claimUid) == false)
            {
                references.Add(new V1OwnerReference()
                {
                    ApiVersion = ClaimApiVersion,
                    Kind = ClaimKind,
                    Name = dataVolumeClaim.Name(),
                    Uid = claimUid,
                });
                changed = true;
            }

            if (changed)
                metadata.OwnerReferences = references;

            return changed;
        }

        /// <summary>
        /// Returns whether <paramref name="previous"/>, a login Secret the operator created for the Instance under
        /// another name, can be deleted now that <paramref name="current"/> is the Instance's login Secret: only when
        /// <paramref name="current"/> holds the same credentials, as it does when it was created from
        /// <paramref name="previous"/>. Otherwise <paramref name="previous"/> may hold the only admin password Seq's
        /// data volume accepts, for example when <paramref name="current"/> is a Secret the user supplied, and it is
        /// kept.
        /// </summary>
        /// <param name="previous"></param>
        /// <param name="current"></param>
        /// <returns></returns>
        public static bool CanRetire(V1Secret previous, V1Secret current)
        {
            // a Secret without a password never unlocked anything
            if (previous.Data is null || previous.Data.TryGetValue("password", out var previousPassword) == false)
                return true;

            if (current.Data is null || current.Data.TryGetValue("password", out var currentPassword) == false)
                return false;

            if (previousPassword.AsSpan().SequenceEqual(currentPassword) == false)
                return false;

            // Seq may still hold the first-run password, if the operator never got to change it
            if (previous.Data.TryGetValue("firstRun", out var previousFirstRun))
                return current.Data.TryGetValue("firstRun", out var currentFirstRun) && previousFirstRun.AsSpan().SequenceEqual(currentFirstRun);

            return true;
        }

        /// <summary>
        /// Explains a deployed Instance's login being refused. The operator sets the admin password itself, from the
        /// login Secret, when Seq first starts on an empty volume; if neither password is accepted, the volume was
        /// set up with another Secret's.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="loginSecretRef"></param>
        /// <returns></returns>
        public static string CredentialsRejectedMessage(V1Instance instance, V1SecretReference loginSecretRef)
        {
            var secretNamespace = loginSecretRef.NamespaceProperty ?? instance.Namespace();
            var claimName = DataVolumeClaimName(instance);
            return $"Instance {instance.Namespace()}/{instance.Name()} cannot sign in to Seq: Seq rejects the passwords in login Secret {secretNamespace}/{loginSecretRef.Name}. " +
                $"Seq's data volume, PersistentVolumeClaim {instance.Namespace()}/{claimName}, was set up with a different admin password, most likely by an earlier Instance of the same name whose login Secret has since been deleted. " +
                $"Restore that Secret, or delete the PersistentVolumeClaim to start again with an empty Seq.";
        }

    }

}
