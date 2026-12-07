namespace Alethic.Seq.Operator
{

    /// <summary>
    /// A resource the operator writes to Seq, with a spec holding the configuration to apply and a status holding what
    /// Seq last reported.
    /// </summary>
    /// <typeparam name="TSpec">The type of the resource's spec.</typeparam>
    /// <typeparam name="TStatus">The type of the resource's status.</typeparam>
    /// <typeparam name="TConf">The type of the configuration in the spec that is applied to Seq.</typeparam>
    /// <typeparam name="TInfo">The type of the information read back from Seq and shown in status.</typeparam>
    public interface V1Entity<TSpec, TStatus, TConf, TInfo>
        where TSpec : V1EntitySpec<TConf>
        where TStatus : V1EntityStatus<TInfo>
        where TConf : class
        where TInfo : class
    {

        /// <summary>
        /// Gets the specification of the entity.
        /// </summary>
        TSpec Spec { get; }

        /// <summary>
        /// Gets the current status of the entity.
        /// </summary>
        TStatus Status { get; }

    }

}
