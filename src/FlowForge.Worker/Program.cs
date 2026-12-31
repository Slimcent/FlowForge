using FlowForge.Application.DependencyInjection;
using FlowForge.Infrastructure.BackgroundTasks.Configuration;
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

            builder.Services.AddBackgroundTasks(builder.Configuration);

            IHost host = builder.Build();
            host.Run();
        }
    }
}
