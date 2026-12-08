namespace Alethic.Seq.Operator
{

    /// <summary>
    /// The spec of a resource the operator writes to Seq.
    /// </summary>
    /// <typeparam name="TConf">The settings the operator writes to Seq.</typeparam>
    public interface V1EntitySpec<TConf>
        where TConf : class
    {

        /// <summary>
        /// Configuration to be applied to the entity.
        /// </summary>
        TConf? Conf { get; set; }

    }

}
