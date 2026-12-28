using System.Reflection;

namespace ReziHub.Api.Common.Mediator;

public static class MediatorExtensions
{
    public static IServiceCollection AddCustomMediator(this IServiceCollection services, Assembly assembly)
    {
        services.AddScoped<IMediator, Mediator>();

        var handlerInterfaceType = typeof(IRequestHandler<,>);

        var registrations = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == handlerInterfaceType)
                .Select(i => new { Service = i, Implementation = t }));

        foreach (var registration in registrations)
        {
            services.AddScoped(registration.Service, registration.Implementation);
        }

        return services;
    }
}
