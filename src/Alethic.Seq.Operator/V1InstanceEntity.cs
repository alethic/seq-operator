namespace Alethic.Seq.Operator
{

    /// <summary>
    /// A resource that stands for an object in a Seq instance, such as a Signal or an Alert. Its spec names the
    /// Instance that holds the object, and its status the ID Seq gave it.
    /// </summary>
    /// <typeparam name="TSpec">The type of the resource's spec.</typeparam>
    /// <typeparam name="TStatus">The type of the resource's status.</typeparam>
    /// <typeparam name="TConf">The type of the configuration in the spec that is applied to Seq.</typeparam>
    /// <typeparam name="TInfo">The type of the information read back from Seq and shown in status.</typeparam>
    public interface V1InstanceEntity<TSpec, TStatus, TConf, TInfo> : V1Entity<TSpec, TStatus, TConf, TInfo>
        where TSpec : V1InstanceEntitySpec<TConf>
        where TStatus : V1InstanceEntityStatus<TInfo>
        where TConf : class
        where TInfo : class
    {

    }

}
