using Microsoft.Extensions.DependencyInjection;

namespace Chamados.Application.Routing;

public static class ModuleRegistrationExtensions
{
    /// <summary>Declara os namespaces de mensagem de um contexto (ver ModuleRoute).</summary>
    public static IServiceCollection AddModuleRoute(
        this IServiceCollection services, string moduleKey, params string[] namespaces)
    {
        services.AddSingleton(new ModuleRoute(moduleKey, namespaces));
        return services;
    }
}
