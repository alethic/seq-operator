using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;

using KubeOps.KubernetesClient;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// An <see cref="IKubernetesClient"/> whose <c>GetAsync</c> and <c>ListAsync</c> answer from functions, and whose
    /// every other method fails the test, for code that should only read.
    /// </summary>
    public class FakeKubernetesClient : DispatchProxy
    {

        /// <summary>
        /// Answers <c>GetAsync</c>: given the entity type, name and namespace, returns the entity or <c>null</c>.
        /// </summary>
        Func<Type, string, string?, object?> _get = (_, _, _) => null;

        /// <summary>
        /// Answers <c>ListAsync</c>: given the entity type and namespace, or <c>null</c> for every namespace, returns the
        /// entities.
        /// </summary>
        Func<Type, string?, IEnumerable<object>>? _list;

        /// <summary>
        /// Creates a client whose <c>GetAsync</c> answers with <paramref name="get"/>, and whose <c>ListAsync</c> answers
        /// with <paramref name="list"/>, or fails the test without it.
        /// </summary>
        /// <param name="get"></param>
        /// <param name="list"></param>
        /// <returns></returns>
        public static IKubernetesClient Create(Func<Type, string, string?, object?>? get = null, Func<Type, string?, IEnumerable<object>>? list = null)
        {
            var client = Create<IKubernetesClient, FakeKubernetesClient>();
            if (get is not null)
                ((FakeKubernetesClient)(object)client)._get = get;
            if (list is not null)
                ((FakeKubernetesClient)(object)client)._list = list;

            return client;
        }

        /// <inheritdoc />
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod is { Name: "GetAsync", IsGenericMethod: true } && args is { Length: >= 2 })
            {
                var type = targetMethod.GetGenericArguments()[0];
                var result = _get(type, (string)args[0]!, (string?)args[1]);
                return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(type).Invoke(null, [result]);
            }

            if (targetMethod is { Name: "ListAsync", IsGenericMethod: true } && _list is not null && args is { Length: >= 1 } && args[0] is null or string)
            {
                var type = targetMethod.GetGenericArguments()[0];
                var result = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(type))!;
                foreach (var item in _list(type, (string?)args[0]))
                    result.Add(item);

                return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(targetMethod.ReturnType.GetGenericArguments()[0]).Invoke(null, [result]);
            }

            throw new NotSupportedException($"{targetMethod?.Name} is not expected to be called.");
        }

    }

}
