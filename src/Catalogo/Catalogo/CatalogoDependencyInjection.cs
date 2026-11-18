using Catalogo.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Catalogo;

/// <summary>
/// Registra as implementações de Infrastructure do contexto Catalogo; Mediator, rotas e validators vêm de AddApplication().
/// Único ponto do módulo, além da própria Infrastructure interna, que lê IConfiguration
/// diretamente (arquitetura/10-configuracao-e-segredos.md).
///
/// Os Commands de administração do Catálogo não usam Idempotency-Key, então o contexto não
/// registra IIdempotencyStore; o primeiro Command que precisar dele falha alto no ModuleService
/// em vez de usar a porta de outro contexto.
/// </summary>
public static class CatalogoDependencyInjection
{
    public static IServiceCollection AddCatalogoModule(
        this IServiceCollection services, IConfiguration configuration)
    {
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

        // Cada camada registra a própria checagem, a Api só agrega em /health
        // (arquitetura/06-contrato-erro-http-idempotencia-e-concorrencia.md, "Health checks e
        // rate limiting"). CatalogoDbContext é internal ao módulo; a Api nunca precisa
        // conhecê-lo para agregar esta checagem em /health.
        services.AddHealthChecks()
            .AddDbContextCheck<CatalogoDbContext>(name: "catalogo-db");

        return services;
    }
}
