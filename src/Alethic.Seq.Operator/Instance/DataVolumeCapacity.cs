using System.Collections.Generic;

using k8s.Models;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Sizes Seq's data volume. A StatefulSet's volume claim templates can't be changed once it exists, so the template
    /// carries the capacity the claim is first created with, and a later capacity is applied to the claim itself.
    /// Kubernetes can grow a claim whose storage class allows expansion, but never shrink one.
    /// </summary>
    static class DataVolumeCapacity
    {

        /// <summary>
        /// The capacity of a data volume when the Instance names none.
        /// </summary>
        public const string DefaultCapacity = "32Gi";

        /// <summary>
        /// Gets the capacity the deployment asks for.
        /// </summary>
        /// <param name="deployment"></param>
        /// <returns></returns>
        public static ResourceQuantity Desired(V1InstanceDeploymentSpec deployment) => new(deployment.Persistence?.Capacity ?? DefaultCapacity);

        /// <summary>
        /// Gets the storage a claim currently requests, if any.
        /// </summary>
        /// <param name="claim"></param>
        /// <returns></returns>
        public static ResourceQuantity? Requested(V1PersistentVolumeClaim claim) =>
            claim.Spec?.Resources?.Requests is { } requests && requests.TryGetValue("storage", out var storage) ? storage : null;

        /// <summary>
        /// Raises the claim's storage request to the desired capacity. Returns <c>true</c> if the claim was changed.
        /// A desired capacity at or below the current request leaves the claim as it is.
        /// </summary>
        /// <param name="claim"></param>
        /// <param name="desired"></param>
        /// <returns></returns>
        public static bool Grow(V1PersistentVolumeClaim claim, ResourceQuantity desired)
        {
            if (Requested(claim) is { } requested && desired.ToDecimal() <= requested.ToDecimal())
                return false;

            claim.Spec ??= new V1PersistentVolumeClaimSpec();
            claim.Spec.Resources ??= new V1VolumeResourceRequirements();
            claim.Spec.Resources.Requests ??= new Dictionary<string, ResourceQuantity>();
            claim.Spec.Resources.Requests["storage"] = desired;
            return true;
        }

        /// <summary>
        /// Gets whether the desired capacity is below what the claim already requests, which can't be applied.
        /// </summary>
        /// <param name="claim"></param>
        /// <param name="desired"></param>
        /// <returns></returns>
        public static bool IsShrink(V1PersistentVolumeClaim claim, ResourceQuantity desired) =>
            Requested(claim) is { } requested && desired.ToDecimal() < requested.ToDecimal();

    }

}
