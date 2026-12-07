using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;

using k8s;
using k8s.Models;

namespace Alethic.Seq.Operator.Conversion
{

    /// <summary>
    /// Converts a kind between v1 and the frozen schema of its v1alpha1 version without losing what only v1 can hold.
    /// </summary>
    /// <remarks>
    /// The API server stores v1 and converts through the operator's conversion webhook for a client that reads or
    /// writes v1alpha1. A v1alpha1 client writes back the whole object it read, so anything v1alpha1 cannot hold would be
    /// lost on its first write. Converting down to v1alpha1 therefore records the v1 spec and status in the
    /// <see cref="PreservedAnnotation"/> annotation whenever v1alpha1 cannot hold all of it; converting up starts from
    /// that record, lays the v1alpha1 fields over it, so that a v1alpha1 client's changes win, and drops the annotation.
    /// The annotation is never stored, since v1 is the storage version.
    /// </remarks>
    public static class V1alpha1Conversion
    {

        /// <summary>
        /// The annotation a v1alpha1 object carries the v1 spec and status in.
        /// </summary>
        public const string PreservedAnnotation = "seq.k8s.datalust.co/v1-preserved";

        sealed class Preserved<TSpec, TStatus>
        {

            [System.Text.Json.Serialization.JsonPropertyName("spec")]
            public TSpec? Spec { get; set; }

            [System.Text.Json.Serialization.JsonPropertyName("status")]
            public TStatus? Status { get; set; }

        }

        /// <summary>
        /// Converts <paramref name="source"/> down to v1alpha1 with <paramref name="down"/>, recording its spec and status
        /// in <see cref="PreservedAnnotation"/> if converting the result back up with <paramref name="overlay"/> would not
        /// give them back.
        /// </summary>
        public static TDown Down<TUp, TUpSpec, TUpStatus, TDown>(TUp source, Func<TUp, TDown> down, Action<TDown, TUp> overlay)
            where TUp : IKubernetesObject<V1ObjectMeta>, ISpec<TUpSpec>, IStatus<TUpStatus>, new()
            where TDown : IKubernetesObject<V1ObjectMeta>
        {
            var result = Stamp(down(source));
            result.Metadata = source.Metadata;

            var annotations = result.Metadata.Annotations is { } a ? new Dictionary<string, string>(a) : new Dictionary<string, string>();
            annotations.Remove(PreservedAnnotation);

            // what v1alpha1 alone would give back
            var roundTrip = new TUp();
            overlay(result, roundTrip);

            var preserved = Serialize(new Preserved<TUpSpec, TUpStatus> { Spec = source.Spec, Status = source.Status });
            if (preserved != Serialize(new Preserved<TUpSpec, TUpStatus> { Spec = roundTrip.Spec, Status = roundTrip.Status }))
                annotations[PreservedAnnotation] = preserved;

            result.Metadata.Annotations = annotations.Count > 0 ? annotations : null;
            return result;
        }

        /// <summary>
        /// Converts <paramref name="source"/> up to v1: starts from the spec and status recorded in
        /// <see cref="PreservedAnnotation"/>, if any, and lays the v1alpha1 fields over them with <paramref name="overlay"/>.
        /// </summary>
        public static TUp Up<TDown, TUp, TUpSpec, TUpStatus>(TDown source, Action<TDown, TUp> overlay)
            where TDown : IKubernetesObject<V1ObjectMeta>
            where TUp : IKubernetesObject<V1ObjectMeta>, ISpec<TUpSpec>, IStatus<TUpStatus>, new()
        {
            var result = Stamp(new TUp { Metadata = source.Metadata });

            if (result.Metadata.Annotations is { } annotations && annotations.TryGetValue(PreservedAnnotation, out var text))
            {
                // a record that no longer parses is ignored rather than failing every read of the object
                if (TryDeserialize<Preserved<TUpSpec, TUpStatus>>(text) is { } preserved)
                {
                    if (preserved.Spec is not null)
                        result.Spec = preserved.Spec;

                    if (preserved.Status is not null)
                        result.Status = preserved.Status;
                }

                var remaining = new Dictionary<string, string>(annotations);
                remaining.Remove(PreservedAnnotation);
                result.Metadata.Annotations = remaining.Count > 0 ? remaining : null;
            }

            overlay(source, result);
            return result;
        }

        /// <summary>
        /// Sets <c>apiVersion</c> and <c>kind</c> to those of the type <paramref name="value"/> is.
        /// </summary>
        static T Stamp<T>(T value) where T : IKubernetesObject
        {
            var entity = typeof(T).GetCustomAttribute<KubernetesEntityAttribute>() ?? throw new InvalidOperationException($"{typeof(T).Name} is not a Kubernetes entity.");
            value.ApiVersion = string.IsNullOrEmpty(entity.Group) ? entity.ApiVersion : $"{entity.Group}/{entity.ApiVersion}";
            value.Kind = entity.Kind;
            return value;
        }

        static string Serialize<T>(T value) => KubernetesJson.Serialize(value);

        static T? TryDeserialize<T>(string text) where T : class
        {
            try
            {
                return KubernetesJson.Deserialize<T>(text);
            }
            catch (JsonException)
            {
                return null;
            }
        }

    }

}
