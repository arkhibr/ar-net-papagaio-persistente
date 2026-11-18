using NetArchTest.Rules;
using Xunit;

namespace Chamados.ArchitectureTests;

/// <summary>
/// Chamados e Catálogo dividem os assemblies, então o compilador não impede mais um contexto de
/// usar a entidade ou o repositório do outro. A única ponte permitida é enviar a Query/Command
/// pública do outro contexto via ISender.
/// </summary>
public class ContextosTests
{
    [Theory]
    [InlineData("Chamados", "Catalogo")]
    [InlineData("Catalogo", "Chamados")]
    public void Application_de_um_contexto_nao_usa_entidade_nem_porta_do_outro(string origem, string destino) =>
        CamadasTests.AssertSucesso(CamadasTests.NaoVazia(Types.InAssembly(CamadasTests.Application)
            .That().ResideInNamespaceMatching($@"^Chamados\.Application\.(Commands|Queries|Validators|Interfaces)\.{origem}$"), $"Application {origem}")
            .ShouldNot().HaveDependencyOnAny(
                $"Chamados.Domain.Entities.{destino}",
                $"Chamados.Domain.Events.{destino}",
                $"Chamados.Application.Interfaces.{destino}")
            .GetResult());

    [Theory]
    [InlineData("Chamados", "Catalogo")]
    [InlineData("Catalogo", "Chamados")]
    public void Configuracao_de_persistencia_de_um_contexto_nao_usa_entidade_do_outro(string origem, string destino) =>
        CamadasTests.AssertSucesso(CamadasTests.NaoVazia(Types.InAssembly(CamadasTests.Infrastructure)
            .That().ResideInNamespace($"Chamados.Infrastructure.Persistence.Configurations.{origem}"), $"Configurations {origem}")
            .ShouldNot().HaveDependencyOnAny($"Chamados.Domain.Entities.{destino}")
            .GetResult());

    [Theory]
    [InlineData("Chamados", "Catalogo")]
    [InlineData("Catalogo", "Chamados")]
    public void Domain_de_um_contexto_nao_usa_entidade_nem_evento_do_outro(string origem, string destino) =>
        CamadasTests.AssertSucesso(CamadasTests.NaoVazia(Types.InAssembly(CamadasTests.Domain)
            .That().ResideInNamespaceMatching($@"^Chamados\.Domain\.(Entities|Events)\.{origem}$"), $"Domain {origem}")
            .ShouldNot().HaveDependencyOnAny(
                $"Chamados.Domain.Entities.{destino}",
                $"Chamados.Domain.Events.{destino}")
            .GetResult());

    [Theory]
    [InlineData("Chamados", "Catalogo")]
    [InlineData("Catalogo", "Chamados")]
    public void Repositorios_e_servicos_de_um_contexto_nao_usam_o_outro(string origem, string destino) =>
        CamadasTests.AssertSucesso(CamadasTests.NaoVazia(Types.InAssembly(CamadasTests.Infrastructure)
            .That().ResideInNamespaceMatching(@"^Chamados\.Infrastructure\.(Repositories|Services)$")
            .And().HaveDependencyOn($"Chamados.Infrastructure.Persistence.{origem}DbContext"), $"Repositories/Services com {origem}DbContext")
            .ShouldNot().HaveDependencyOnAny(
                $"Chamados.Infrastructure.Persistence.{destino}DbContext",
                $"Chamados.Application.Interfaces.{destino}",
                $"Chamados.Domain.Entities.{destino}")
            .GetResult());
}
