using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.Shared
{

    /// <summary>
    /// A combination of signals that limits the events something considers. Set exactly one of <see cref="Id"/>,
    /// <see cref="SignalRef"/>, <see cref="Union"/> and <see cref="Intersection"/>, or none of them for no signals at all.
    /// The operands of a union or intersection may themselves be a union or intersection of single signals, so the
    /// expression can be an intersection of unions or a union of intersections.
    /// </summary>
    public class SignalExpression
    {

        /// <summary>
        /// The ID of a signal in Seq, such as <c>signal-m33301</c>.
        /// </summary>
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; set; }

        /// <summary>
        /// A Signal resource.
        /// </summary>
        [JsonPropertyName("signalRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1EntityReference? SignalRef { get; set; }

        /// <summary>
        /// Events matching any of the operands.
        /// </summary>
        [JsonPropertyName("union")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<SignalExpressionOperand>? Union { get; set; }

        /// <summary>
        /// Events matching all of the operands.
        /// </summary>
        [JsonPropertyName("intersection")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<SignalExpressionOperand>? Intersection { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the expression, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="path">Where the expression is in the spec, for the message.</param>
        /// <returns></returns>
        public string? Validate(string path)
        {
            if (Id is null && SignalRef is null && Union is null && Intersection is null)
                return null;

            return SignalExpressions.Validate(path, Id, SignalRef, Union, Intersection, (o, p) => o.Validate(p));
        }

        /// <summary>
        /// Returns every Signal resource the expression references.
        /// </summary>
        /// <returns></returns>
        public IEnumerable<V1EntityReference> References()
        {
            return SignalExpressions.References(SignalRef, Union, Intersection, o => o.References());
        }

        /// <summary>
        /// Builds the expression Seq uses, or <c>null</c> for no signals.
        /// </summary>
        /// <param name="idOf">Gives the Seq ID of a referenced Signal resource.</param>
        /// <returns></returns>
        public SignalExpressionPart? ToApi(Func<V1EntityReference, string> idOf)
        {
            if (Id is null && SignalRef is null && Union is null && Intersection is null)
                return null;

            return SignalExpressions.ToApi(Id, SignalRef, Union, Intersection, idOf, (o, f) => o.ToApi(f));
        }

    }

    /// <summary>
    /// An operand of a <see cref="SignalExpression"/> union or intersection. Set exactly one of <see cref="Id"/>,
    /// <see cref="SignalRef"/>, <see cref="Union"/> and <see cref="Intersection"/>.
    /// </summary>
    public class SignalExpressionOperand
    {

        /// <summary>
        /// The ID of a signal in Seq, such as <c>signal-m33301</c>.
        /// </summary>
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; set; }

        /// <summary>
        /// A Signal resource.
        /// </summary>
        [JsonPropertyName("signalRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1EntityReference? SignalRef { get; set; }

        /// <summary>
        /// Events matching any of the signals.
        /// </summary>
        [JsonPropertyName("union")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<SignalExpressionSignal>? Union { get; set; }

        /// <summary>
        /// Events matching all of the signals.
        /// </summary>
        [JsonPropertyName("intersection")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<SignalExpressionSignal>? Intersection { get; set; }

        internal string? Validate(string path)
        {
            return SignalExpressions.Validate(path, Id, SignalRef, Union, Intersection, (s, p) => s.Validate(p));
        }

        internal IEnumerable<V1EntityReference> References()
        {
            return SignalExpressions.References(SignalRef, Union, Intersection, s => s.References());
        }

        internal SignalExpressionPart ToApi(Func<V1EntityReference, string> idOf)
        {
            return SignalExpressions.ToApi(Id, SignalRef, Union, Intersection, idOf, (s, f) => s.ToApi(f));
        }

    }

    /// <summary>
    /// A single signal in a <see cref="SignalExpressionOperand"/> union or intersection. Set exactly one of
    /// <see cref="Id"/> and <see cref="SignalRef"/>.
    /// </summary>
    public class SignalExpressionSignal
    {

        /// <summary>
        /// The ID of a signal in Seq, such as <c>signal-m33301</c>.
        /// </summary>
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; set; }

        /// <summary>
        /// A Signal resource.
        /// </summary>
        [JsonPropertyName("signalRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1EntityReference? SignalRef { get; set; }

        internal string? Validate(string path)
        {
            return SignalExpressions.Validate<SignalExpressionSignal>(path, Id, SignalRef, null, null, (_, _) => null);
        }

        internal IEnumerable<V1EntityReference> References()
        {
            return SignalRef is null ? [] : [SignalRef];
        }

        internal SignalExpressionPart ToApi(Func<V1EntityReference, string> idOf)
        {
            return SignalExpressions.ToApi<SignalExpressionSignal>(Id, SignalRef, null, null, idOf, (_, _) => throw new InvalidOperationException());
        }

    }

    /// <summary>
    /// What the levels of a signal expression have in common, and the conversion of Seq's expressions for status.
    /// </summary>
    static class SignalExpressions
    {

        internal static string? Validate<T>(string path, string? id, V1EntityReference? signalRef, IList<T>? union, IList<T>? intersection, Func<T, string, string?> validate)
        {
            var set = (id is null ? 0 : 1) + (signalRef is null ? 0 : 1) + (union is null ? 0 : 1) + (intersection is null ? 0 : 1);
            if (set != 1)
                return $"{path} must set exactly one of id, signalRef, union and intersection";

            if (id is not null && string.IsNullOrWhiteSpace(id))
                return $"{path}.id is empty";

            if (signalRef is not null && string.IsNullOrWhiteSpace(signalRef.Name))
                return $"{path}.signalRef has no name";

            foreach (var (operands, name) in new[] { (union, "union"), (intersection, "intersection") })
            {
                if (operands is null)
                    continue;

                if (operands.Count == 0)
                    return $"{path}.{name} is empty";

                for (var i = 0; i < operands.Count; i++)
                {
                    if (operands[i] is null)
                        return $"{path}.{name}[{i}] is empty";

                    if (validate(operands[i], $"{path}.{name}[{i}]") is string msg)
                        return msg;
                }
            }

            return null;
        }

        internal static IEnumerable<V1EntityReference> References<T>(V1EntityReference? signalRef, IList<T>? union, IList<T>? intersection, Func<T, IEnumerable<V1EntityReference>> references)
        {
            if (signalRef is not null)
                yield return signalRef;

            foreach (var operand in (union ?? []).Concat(intersection ?? []))
                foreach (var reference in references(operand))
                    yield return reference;
        }

        internal static SignalExpressionPart ToApi<T>(string? id, V1EntityReference? signalRef, IList<T>? union, IList<T>? intersection, Func<V1EntityReference, string> idOf, Func<T, Func<V1EntityReference, string>, SignalExpressionPart> toApi)
        {
            if (id is not null)
                return SignalExpressionPart.Signal(id);

            if (signalRef is not null)
                return SignalExpressionPart.Signal(idOf(signalRef));

            if (union is { Count: > 0 })
                return union.Select(i => toApi(i, idOf)).Aggregate(SignalExpressionPart.Union);

            if (intersection is { Count: > 0 })
                return intersection.Select(i => toApi(i, idOf)).Aggregate(SignalExpressionPart.Intersection);

            throw new InvalidOperationException("The signal expression sets none of id, signalRef, union and intersection.");
        }

        /// <summary>
        /// Writes a signal expression in Seq's notation, or <c>null</c> if it selects every event.
        /// </summary>
        /// <param name="expression"></param>
        /// <returns></returns>
        internal static string? ToInfo(SignalExpressionPart? expression)
        {
            return expression is null || expression.Kind == SignalExpressionKind.None ? null : expression.ToString();
        }

    }

}
