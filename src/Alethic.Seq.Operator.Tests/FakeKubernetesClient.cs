using System;
using System.Reflection;
using System.Threading.Tasks;

using KubeOps.KubernetesClient;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// An <see cref="IKubernetesClient"/> whose <c>GetAsync</c> answers from a function, and whose every other method
    /// fails the test, for code that should only read.
    /// </summary>
    public class FakeKubernetesClient : DispatchProxy
    {

        /// <summary>
        /// Answers <c>GetAsync</c>: given the entity type, name and namespace, returns the entity or <c>null</c>.
        /// </summary>
        Func<Type, string, string?, object?> _get = (_, _, _) => null;

        /// <summary>
        /// Creates a client whose <c>GetAsync</c> answers with <paramref name="get"/>.
        /// </summary>
        /// <param name="get"></param>
        /// <returns></returns>
        public static IKubernetesClient Create(Func<Type, string, string?, object?>? get = null)
        {
            var client = Create<IKubernetesClient, FakeKubernetesClient>();
            if (get is not null)
                ((FakeKubernetesClient)(object)client)._get = get;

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

            throw new NotSupportedException($"{targetMethod?.Name} is not expected to be called.");
        }

    }

}
