using Chamados.Application.UnitTests.Fakes.Behaviors;
using FluentValidation;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Chamados.Application.UnitTests.Routing;

/// <summary>Composição de AddApplication: pipeline, validators e rotas das mensagens reais.</summary>
public class AddApplicationTests
{
    private static readonly System.Reflection.Assembly Application = typeof(DependencyInjection).Assembly;

    [Fact]
    public void Pipeline_behaviors_sao_registrados_na_ordem_fixa()
    {
        var services = new ServiceCollection().AddApplication();

        var ordem = services
            .Where(d => d.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(d => d.ImplementationType)
            .ToArray();

        Assert.Equal(
            new[]
            {
                typeof(LoggingBehavior<,>), typeof(ValidationBehavior<,>), typeof(AuthorizationBehavior<,>),
                typeof(IdempotencyBehavior<,>), typeof(CachingBehavior<,>), typeof(UnitOfWorkBehavior<,>),
            },
            ordem);
    }

    [Fact]
    public void Todo_validator_do_assembly_Application_e_registrado()
    {
        var services = new ServiceCollection().AddApplication();
        var registrados = services.Select(d => d.ImplementationType).Where(t => t is not null).ToHashSet();

        var existentes = Application.GetTypes()
            .Where(t => t is { IsAbstract: false, IsGenericTypeDefinition: false }
                && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValidator<>)))
            .ToArray();

        Assert.NotEmpty(existentes);
        Assert.All(existentes, t => Assert.Contains(t, registrados));
    }

    [Theory]
    [InlineData(typeof(AbrirChamadoCommand), Contextos.Chamados)]
    [InlineData(typeof(ObterChamadoQuery), Contextos.Chamados)]
    [InlineData(typeof(CriarEquipeCommand), Contextos.Catalogo)]
    [InlineData(typeof(EquipesQuery), Contextos.Catalogo)]
    [InlineData(typeof(CategoriasDeServicoQuery), Contextos.Catalogo)]
    [InlineData(typeof(ResolverEquipeESlaQuery), Contextos.Catalogo)]
    public void Mensagens_reais_sao_roteadas_ao_contexto_dono(Type mensagem, string contexto)
    {
        using var provider = new ServiceCollection().AddApplication().BuildServiceProvider();

        Assert.Equal(contexto, provider.GetRequiredService<ModuleRouter>().ModuleKeyFor(mensagem));
    }

    [Fact]
    public void Toda_mensagem_do_assembly_Application_tem_rota()
    {
        using var provider = new ServiceCollection().AddApplication().BuildServiceProvider();
        var router = provider.GetRequiredService<ModuleRouter>();

        var mensagens = Application.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false }
                && t.Namespace?.StartsWith("Chamados.Application", StringComparison.Ordinal) == true
                && typeof(IMessage).IsAssignableFrom(t))
            .ToArray();

        Assert.NotEmpty(mensagens);
        var semRota = mensagens.Where(t =>
        {
            try { router.ModuleKeyFor(t); return false; }
            catch (InvalidOperationException) { return true; }
        }).Select(t => t.FullName);
        Assert.Empty(semRota);
    }
}
