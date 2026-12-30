using FlowForge.Application.DependencyInjection;
using FlowForge.Data.DependencyInjection;
using FlowForge.Infrastructure.Extensions;

namespace FlowForge.Api
{
    public class Program
    {
        public static void Main(string[] args)
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

            builder.AddLocalEnvironment();

            builder.Services.AddFlowForgeApplication();
            builder.Services.AddFlowForgeData();

            builder.Services.AddControllers();
            builder.Services.AddOpenApi();

            WebApplication app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();

                app.UseSwaggerUI(options =>
                {
                    options.SwaggerEndpoint("/openapi/v1.json", "FlowForge API v1");
                });
            }

            app.UseHttpsRedirection();

            app.UseAuthorization();

            app.MapControllers();

            app.Run();
        }
    }
}