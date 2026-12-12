using System.Collections.Generic;
using System.Text.Json.Serialization;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.ReferenceGrants
{

    /// <summary>
    /// Which resources in other namespaces may reference which resources in the namespace of the ReferenceGrant.
    /// </summary>
    public class V1ReferenceGrantSpec
    {

        /// <summary>
        /// The resources that may reference: any one entry matching the referencing resource is enough.
        /// </summary>
        [JsonPropertyName("from")]
        [Required]
        public IList<V1ReferenceGrantFrom> From { get; set; } = [];

        /// <summary>
        /// The resources in this namespace they may reference: any one entry matching the referenced resource is
        /// enough.
        /// </summary>
        [JsonPropertyName("to")]
        [Required]
        public IList<V1ReferenceGrantTo> To { get; set; } = [];

    }

}
