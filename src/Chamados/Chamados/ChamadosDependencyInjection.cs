using Chamados.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Chamados;

/// <summary>
/// Registra as implementações de Infrastructure do contexto Chamados; Mediator, rotas e validators vêm de AddApplication().
/// Único ponto do módulo, além da própria Infrastructure interna, que lê IConfiguration
/// diretamente (arquitetura/10).
/// </summary>
public static class ChamadosDependencyInjection
{
    public static IServiceCollection AddChamadosModule(
        this IServiceCollection services, IConfiguration configuration)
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

        // Cada camada registra a própria checagem, a Api só agrega em /health
        // (arquitetura/06-contrato-erro-http-idempotencia-e-concorrencia.md, "Health checks e
        // rate limiting" — o exemplo de referência do próprio documento mostra este padrão:
        // cada módulo chama AddHealthChecks().AddDbContextCheck<T>() dentro do próprio método
        // de extensão de DependencyInjection). ChamadosDbContext é internal ao módulo; a Api
        // nunca precisa conhecê-lo para agregar esta checagem em /health.
        services.AddHealthChecks()
            .AddDbContextCheck<ChamadosDbContext>(name: "chamados-db");

        return services;
    }
}
