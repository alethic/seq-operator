namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstancePermissionNamespaceFrom"/>, frozen as released.
    /// Which namespaces an <see cref="V1InstancePermission"/> applies to.
    /// </summary>
    public enum V1alpha1InstancePermissionNamespaceFrom
    {

        /// <summary>
        /// Entities in all namespaces may be attached to this Instance.
        /// </summary>
        All,

        /// <summary>
        /// Only entities in namespaces selected by the selector may be attached to this Instnace.
        /// </summary>
        Selector,

        /// <summary>
        /// Only entities in the same namespace as the Instance may be attached to this Instance.
        /// </summary>
        Same,

        /// <summary>
        /// No entities may be attached to this Instance.
        /// </summary>
        None,

    }

}
