using FlowForge.Application.DependencyInjection;
using FlowForge.Data.DependencyInjection;
using FlowForge.Infrastructure.Extensions;

namespace FlowForge.Worker
{
    public class Program
    {
        public static void Main(string[] args)
        {
            HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

            builder.AddLocalEnvironment();
            builder.Services.AddFlowForgeApplication();
            builder.Services.AddFlowForgeData();

            builder.Services.AddHostedService<Worker>();

            IHost host = builder.Build();
            host.Run();
        }
    }
}
