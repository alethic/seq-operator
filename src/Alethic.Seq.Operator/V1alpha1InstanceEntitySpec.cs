namespace Alethic.Seq.Operator
{

    public interface V1alpha1InstanceEntitySpec<TConf> : V1alpha1EntitySpec<TConf>
        where TConf : class
    {

        V1alpha1InstanceReference? InstanceRef { get; set; }

        /// <summary>
        /// Configuration applied only when the operator creates the entity. Merged beneath <see cref="V1alpha1EntitySpec{TConf}.Conf"/>,
        /// which wins where both specify a value. Never reapplied on update.
        /// </summary>
        TConf? Init { get; set; }

    }

}
