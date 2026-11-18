using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Chamados.Infrastructure;

/// <summary>
/// Composição da camada Infrastructure, chamada pela Api depois de AddApplication(). Registra, por
/// contexto, as portas keyed que os behaviors resolvem via IModuleService (chave = Contextos.X),
/// os DbContexts (um SQLite por contexto, ADR-0014), repositórios e health checks. Único ponto
/// da camada que lê IConfiguration diretamente (arquitetura/10).
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        AddChamados(services, configuration);
        AddCatalogo(services, configuration);
        return services;
    }

    private static void AddChamados(IServiceCollection services, IConfiguration configuration)
    {
        services.AddKeyedScoped<IUnitOfWork, ChamadosUnitOfWork>(Contextos.Chamados);
        services.AddKeyedScoped<IIdempotencyStore, IdempotencyStore>(Contextos.Chamados);
        services.AddKeyedScoped<IAuthorizationContext, ChamadoAuthorizationContext>(Contextos.Chamados);

        services
            .AddOptions<ChamadosOptions>()
            .Configure(options => configuration.GetSection(ChamadosOptions.SectionName).Bind(options))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddDbContext<ChamadosDbContext>((serviceProvider, options) =>
        {
            var chamadosOptions = serviceProvider.GetRequiredService<IOptions<ChamadosOptions>>().Value;
            options.UseSqlite(chamadosOptions.ConnectionString);
            options.AddInterceptors(new RowVersionInterceptor());
        });

        services.AddScoped<IChamadoRepository, ChamadoRepository>();
        services.AddScoped<IChamadoLeitura, ChamadoLeitura>();
        services.AddScoped<IEquipeDoUsuarioResolver, EquipeDoUsuarioResolver>();
        services.AddScoped<IDatabaseInitializer, ChamadosDatabaseInitializer>();

        services.AddHealthChecks().AddDbContextCheck<ChamadosDbContext>(name: "chamados-db");
    }

    private static void AddCatalogo(IServiceCollection services, IConfiguration configuration)
    {
        // Administração do Catálogo não usa Idempotency-Key (ADR-0009): sem IIdempotencyStore keyed.
        services.AddKeyedScoped<IUnitOfWork, CatalogoUnitOfWork>(Contextos.Catalogo);
        services.AddKeyedScoped<IAuthorizationContext, CatalogoAuthorizationContext>(Contextos.Catalogo);

        services
            .AddOptions<CatalogoOptions>()
            .Configure(options => configuration.GetSection(CatalogoOptions.SectionName).Bind(options))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddDbContext<CatalogoDbContext>((serviceProvider, options) =>
        {
            var catalogoOptions = serviceProvider.GetRequiredService<IOptions<CatalogoOptions>>().Value;
            options.UseSqlite(catalogoOptions.ConnectionString);
        });

        services.AddScoped<ICategoriaDeServicoRepository, CategoriaDeServicoRepository>();
        services.AddScoped<IMembroDeEquipeRepository, MembroDeEquipeRepository>();
        services.AddScoped<IEquipeRepository, EquipeRepository>();
        services.AddScoped<IDatabaseInitializer, CatalogoDatabaseInitializer>();

        services.AddHealthChecks().AddDbContextCheck<CatalogoDbContext>(name: "catalogo-db");
    }
}
