using Microsoft.Extensions.DependencyInjection;
using FlowForge.Application.Interfaces;

namespace FlowForge.Application.Services;

public sealed class ServiceFactory : IServiceFactory
{
    private readonly IServiceProvider _services;

    public ServiceFactory(IServiceProvider services)
    {
        _services = services;
    }

    public T GetService<T>() where T : class => _services.GetRequiredService<T>();
}
