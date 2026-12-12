using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Permissions on ExpressionIndex resources in the namespaces an <see cref="V1InstancePermission"/> applies to. An
    /// ExpressionIndex never adopts an expression index Seq already has, other than one it created itself without
    /// recording it, so there is no permission to attach.
    /// </summary>
    public class V1InstanceExpressionIndexPermissions
    {

        /// <summary>
        /// Allowed to create new expression indexes.
        /// </summary>
        [JsonPropertyName("create")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Create { get; set; }

    }

}
