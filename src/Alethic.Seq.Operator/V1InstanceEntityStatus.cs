namespace Alethic.Seq.Operator
{

    /// <summary>
    /// The status of a resource that lives in a Seq instance.
    /// </summary>
    /// <typeparam name="TConf">The object as Seq last reported it.</typeparam>
    public interface V1InstanceEntityStatus<TConf> : V1EntityStatus<TConf>
        where TConf : class
    {

        /// <summary>
        /// The ID Seq gave the object, once it has been created or adopted.
        /// </summary>
        string? Id { get; set; }

        /// <summary>
        /// The Seq server that holds the object <see cref="Id"/> names: the endpoint of a remote Instance, or the
        /// namespace and name of a deployed one. An ID means nothing to any other Seq server, so once the Instance the
        /// resource references reaches a different one, the operator stops using the ID and creates or adopts the
        /// object there instead.
        /// </summary>
        string? Server { get; set; }

    }

}
