namespace Alethic.Seq.Operator.Shared
{

    /// <summary>
    /// The kind of a join in a query's <c>from</c> clause.
    /// </summary>
    public enum V1JoinKind
    {

        /// <summary>
        /// Joins each row to the rows a set function, such as <c>unnest</c>, produces for it.
        /// </summary>
        Lateral,

    }

}
