namespace Alethic.Seq.Operator
{

    /// <summary>
    /// The spec of a resource that lives in a Seq instance.
    /// </summary>
    /// <typeparam name="TConf">The settings the operator writes to Seq.</typeparam>
    public interface V1InstanceEntitySpec<TConf> : V1EntitySpec<TConf>
        where TConf : class
    {

        /// <summary>
        /// The Instance whose Seq holds the object.
        /// </summary>
        V1InstanceReference? InstanceRef { get; set; }

    }

}
