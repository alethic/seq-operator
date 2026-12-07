using System.Collections.Generic;
using System.Text.Json.Serialization;

using k8s.Models;

namespace Alethic.Seq.Operator
{

    /// <summary>
    /// The status of a resource the operator writes to Seq.
    /// </summary>
    /// <typeparam name="TInfo">The object as Seq last reported it.</typeparam>
    public interface V1EntityStatus<TInfo>
        where TInfo : class
    {

        /// <summary>
        /// The object as Seq last reported it.
        /// </summary>
        TInfo? Info { get; set; }

        /// <summary>
        /// The conditions the operator last observed for the resource.
        /// </summary>
        IList<V1EntityCondition> Conditions { get; set; }

    }

}
