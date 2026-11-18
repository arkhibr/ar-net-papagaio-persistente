using FluentValidation;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Chamados.Application;

/// <summary>
/// Composição da camada Application, chamada uma vez pela Api antes de AddInfrastructure:
/// Mediator (gerado neste assembly), rotas de contexto, validators e pipeline behaviors.
///
/// ORDEM DE REGISTRO = ORDEM DE EXECUÇÃO dos behaviors (o container nativo resolve
/// IEnumerable&lt;T&gt; na ordem de adição; arquitetura/03-commands-e-queries.md):
///
///   Logging → Validation → Authorization → Idempotency → Caching → UnitOfWork → Handler
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Lifetime Scoped fixado por [assembly: MediatorOptions] em AssemblyInfo.cs.
        services.AddMediator();

        services.AddModuleRoute(
            Contextos.Chamados, typeof(AbrirChamadoCommand).Namespace!, typeof(ObterChamadoQuery).Namespace!);
        services.AddModuleRoute(
            Contextos.Catalogo, typeof(CriarEquipeCommand).Namespace!, typeof(CategoriasDeServicoQuery).Namespace!);

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        services.AddMemoryCache();
        services.TryAddSingleton<ICacheInvalidator, MemoryCacheInvalidator>();
        services.AddOptions<IdempotencyOptions>();
        services.TryAddSingleton(TimeProvider.System);

        services.TryAddSingleton<ModuleRouter>();
        services.TryAddScoped(typeof(IModuleService<>), typeof(ModuleService<>));
        services.TryAddScoped<PendingIdempotency>();

        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(AuthorizationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(IdempotencyBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(CachingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(UnitOfWorkBehavior<,>));

        return services;
    }
}
