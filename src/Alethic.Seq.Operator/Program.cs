using System.Threading.Tasks;

using Alethic.Seq.Operator.Options;

using KubeOps.Abstractions.Builder;
using KubeOps.Operator;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Alethic.Seq.Operator
{

    /// <summary>
    /// Entry point of the operator.
    /// </summary>
    public static class Program
    {

        /// <summary>
        /// Runs the operator: registers the Kubernetes operator and its controllers, the conversion webhooks and the
        /// services they use, and serves until shut down.
        /// </summary>
        /// <param name="args">Command-line arguments, passed to the web application builder.</param>
        /// <returns></returns>
        public static Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            var operatorOptions = builder.Configuration.GetSection("Seq:Operator").Get<OperatorOptions>() ?? new OperatorOptions();
            builder.Services.AddKubernetesOperator(s =>
            {
                s.ParallelReconciliation.MaxParallelReconciliations = operatorOptions.Reconciliation.MaxParallelReconciliations;

                // KubeOps would otherwise attach every registered finalizer on each reconciliation, including the
                // retired identifiers that stay registered only so entities already carrying them can drain. Finalizer
                // attachment is owned by V1Controller instead; see EntityFinalizers.
                s.AutoAttachFinalizers = false;

                // only one replica reconciles at a time; the others wait to take over. KubeOps names the lease
                // "<Name>-leader", seq-operator-leader, in the operator's own namespace; the default name is shared
                // by every KubeOps operator, which would then elect one leader between them. Conversion webhooks are
                // served by every replica regardless.
                s.Name = "seq-operator";
                s.LeaderElectionType = LeaderElectionType.Single;
            }).RegisterComponents();

            builder.Services.AddMemoryCache();
            builder.Services.Configure<OperatorOptions>(builder.Configuration.GetSection("Seq:Operator"));
            builder.Services.AddScoped<LookupService>();

            // the conversion webhooks for the kinds whose v1alpha1 schema differs from v1 are MVC controllers
            builder.Services.AddControllers();

            var app = builder.Build();
            app.MapControllers();
            return app.RunAsync();
        }

    }

}
