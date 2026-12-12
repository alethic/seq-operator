using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

using Seq.Api.Model.Signals;

namespace Alethic.Seq.Operator.Shared
{

    /// <summary>
    /// A combination of signals that limits the events something considers. Set exactly one of <see cref="SignalRef"/>,
    /// <see cref="Union"/> and <see cref="Intersection"/>, or none of them for no signals at all.
    /// The operands of a union or intersection may themselves be a union or intersection of single signals, so the
    /// expression can be an intersection of unions or a union of intersections.
    /// </summary>
    public class V1SignalExpression
    {

        /// <summary>
        /// A signal: a Signal resource, or a signal in Seq by its ID, such as the built-in <c>signal-m33301</c>.
        /// </summary>
        [JsonPropertyName("signalRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1EntityReference? SignalRef { get; set; }

        /// <summary>
        /// Events matching any of the operands.
        /// </summary>
        [JsonPropertyName("union")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1SignalExpressionOperand>? Union { get; set; }

        /// <summary>
        /// Events matching all of the operands.
        /// </summary>
        [JsonPropertyName("intersection")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1SignalExpressionOperand>? Intersection { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the expression, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="path">Where the expression is in the spec, for the message.</param>
        /// <returns></returns>
        public string? Validate(string path)
        {
            if (SignalRef is null && Union is null && Intersection is null)
                return null;

            return SignalExpressions.Validate(path, SignalRef, Union, Intersection, (o, p) => o.Validate(p));
        }

        /// <summary>
        /// Returns every signal reference in the expression, by name or by ID, so that each can be checked and resolved.
        /// </summary>
        /// <returns></returns>
        public IEnumerable<V1EntityReference> References()
        {
            return SignalExpressions.References(SignalRef, Union, Intersection, o => o.References());
        }

        /// <summary>
        /// Builds the expression Seq uses, or <c>null</c> for no signals.
        /// </summary>
        /// <param name="idOf">Gives the Seq ID of a Signal resource referenced by name.</param>
        /// <returns></returns>
        public SignalExpressionPart? ToApi(Func<V1EntityReference, string> idOf)
        {
            if (SignalRef is null && Union is null && Intersection is null)
                return null;

            return SignalExpressions.ToApi(SignalRef, Union, Intersection, idOf, (o, f) => o.ToApi(f));
        }

    }

    /// <summary>
    /// An operand of a <see cref="V1SignalExpression"/> union or intersection. Set exactly one of
    /// <see cref="SignalRef"/>, <see cref="Union"/> and <see cref="Intersection"/>.
    /// </summary>
    public class V1SignalExpressionOperand
    {

        /// <summary>
        /// A signal: a Signal resource, or a signal in Seq by its ID, such as the built-in <c>signal-m33301</c>.
        /// </summary>
        [JsonPropertyName("signalRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1EntityReference? SignalRef { get; set; }

        /// <summary>
        /// Events matching any of the signals.
        /// </summary>
        [JsonPropertyName("union")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1SignalExpressionSignal>? Union { get; set; }

        /// <summary>
        /// Events matching all of the signals.
        /// </summary>
        [JsonPropertyName("intersection")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1SignalExpressionSignal>? Intersection { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the operand, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="path">Where the operand is in the spec, for the message.</param>
        /// <returns></returns>
        internal string? Validate(string path)
        {
            return SignalExpressions.Validate(path, SignalRef, Union, Intersection, (s, p) => s.Validate(p));
        }

        /// <summary>
        /// Returns every signal reference in the operand, by name or by ID.
        /// </summary>
        /// <returns></returns>
        internal IEnumerable<V1EntityReference> References()
        {
            return SignalExpressions.References(SignalRef, Union, Intersection, s => s.References());
        }

        /// <summary>
        /// Builds the expression Seq uses for the operand.
        /// </summary>
        /// <param name="idOf">Gives the Seq ID of a Signal resource referenced by name.</param>
        /// <returns></returns>
        internal SignalExpressionPart ToApi(Func<V1EntityReference, string> idOf)
        {
            return SignalExpressions.ToApi(SignalRef, Union, Intersection, idOf, (s, f) => s.ToApi(f));
        }

    }

    /// <summary>
    /// A single signal in a <see cref="V1SignalExpressionOperand"/> union or intersection. Set
    /// <see cref="SignalRef"/>.
    /// </summary>
    public class V1SignalExpressionSignal
    {

        /// <summary>
        /// A signal: a Signal resource, or a signal in Seq by its ID, such as the built-in <c>signal-m33301</c>.
        /// </summary>
        [JsonPropertyName("signalRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1EntityReference? SignalRef { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the signal, or <c>null</c> if there is none.
        /// </summary>
        /// <param name="path">Where the signal is in the spec, for the message.</param>
        /// <returns></returns>
        internal string? Validate(string path)
        {
            if (SignalRef is null)
                return $"{path}.signalRef is required";

            return SignalExpressions.Validate<V1SignalExpressionSignal>(path, SignalRef, null, null, (_, _) => null);
        }

        /// <summary>
        /// Returns the signal reference of the signal, by name or by ID, if any.
        /// </summary>
        /// <returns></returns>
        internal IEnumerable<V1EntityReference> References()
        {
            return SignalRef is not null ? [SignalRef] : [];
        }

        /// <summary>
        /// Builds the expression Seq uses for the signal.
        /// </summary>
        /// <param name="idOf">Gives the Seq ID of a Signal resource referenced by name.</param>
        /// <returns></returns>
        internal SignalExpressionPart ToApi(Func<V1EntityReference, string> idOf)
        {
            return SignalExpressions.ToApi<V1SignalExpressionSignal>(SignalRef, null, null, idOf, (_, _) => throw new InvalidOperationException());
        }

    }

    /// <summary>
    /// What the levels of a signal expression have in common, and the conversion of Seq's expressions for status.
    /// </summary>
    static class SignalExpressions
    {

        /// <summary>
        /// Returns a description of the first problem with one level of an expression, or <c>null</c> if there is none.
        /// Exactly one of <paramref name="signalRef"/>, <paramref name="union"/> and <paramref name="intersection"/> must
        /// be set, a reference must be valid, and a union or intersection must have operands, each valid by
        /// <paramref name="validate"/>.
        /// </summary>
        /// <typeparam name="T">The type of the operands of a union or intersection.</typeparam>
        /// <param name="path">Where the level is in the spec, for the message.</param>
        /// <param name="signalRef"></param>
        /// <param name="union"></param>
        /// <param name="intersection"></param>
        /// <param name="validate">Validates an operand, given where it is in the spec.</param>
        /// <returns></returns>
        internal static string? Validate<T>(string path, V1EntityReference? signalRef, IList<T>? union, IList<T>? intersection, Func<T, string, string?> validate)
        {
            var set = (signalRef is null ? 0 : 1) + (union is null ? 0 : 1) + (intersection is null ? 0 : 1);
            if (set != 1)
                return $"{path} must set exactly one of signalRef, union and intersection";

            if (signalRef?.Validate($"{path}.signalRef") is string referenceMessage)
                return referenceMessage;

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

        /// <summary>
        /// Returns the signal reference of one level of an expression, by name or by ID, if any, followed by those of its
        /// operands. A reference by ID is returned too: it needs no resolving, but it does need checking against the
        /// ReferenceGrants of the namespace that manages the signal.
        /// </summary>
        /// <typeparam name="T">The type of the operands of a union or intersection.</typeparam>
        /// <param name="signalRef"></param>
        /// <param name="union"></param>
        /// <param name="intersection"></param>
        /// <param name="references">Gives the Signal resources an operand references.</param>
        /// <returns></returns>
        internal static IEnumerable<V1EntityReference> References<T>(V1EntityReference? signalRef, IList<T>? union, IList<T>? intersection, Func<T, IEnumerable<V1EntityReference>> references)
        {
            if (signalRef is not null)
                yield return signalRef;

            foreach (var operand in (union ?? []).Concat(intersection ?? []))
                foreach (var reference in references(operand))
                    yield return reference;
        }

        /// <summary>
        /// Builds the expression Seq uses for one level of an expression: the signal it references, or the union or
        /// intersection of its operands. Throws if none of them is set.
        /// </summary>
        /// <typeparam name="T">The type of the operands of a union or intersection.</typeparam>
        /// <param name="signalRef"></param>
        /// <param name="union"></param>
        /// <param name="intersection"></param>
        /// <param name="idOf">Gives the Seq ID of a Signal resource referenced by name.</param>
        /// <param name="toApi">Builds the expression Seq uses for an operand.</param>
        /// <returns></returns>
        internal static SignalExpressionPart ToApi<T>(V1EntityReference? signalRef, IList<T>? union, IList<T>? intersection, Func<V1EntityReference, string> idOf, Func<T, Func<V1EntityReference, string>, SignalExpressionPart> toApi)
        {
            if (signalRef is not null)
                return SignalExpressionPart.Signal(signalRef.Id ?? idOf(signalRef));

            if (union is { Count: > 0 })
                return union.Select(i => toApi(i, idOf)).Aggregate(SignalExpressionPart.Union);

            if (intersection is { Count: > 0 })
                return intersection.Select(i => toApi(i, idOf)).Aggregate(SignalExpressionPart.Intersection);

            throw new InvalidOperationException("The signal expression sets none of signalRef, union and intersection.");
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
