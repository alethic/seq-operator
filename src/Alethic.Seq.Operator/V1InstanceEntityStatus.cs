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

    }

}
