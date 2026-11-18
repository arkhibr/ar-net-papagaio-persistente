using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace Chamados.ArchitectureTests;

/// <summary>Direção de dependência: Domain ← Application ← Infrastructure ← Api.</summary>
public class CamadasTests
{
    internal static readonly Assembly Domain = typeof(Chamados.Domain.Common.AggregateRoot).Assembly;
    internal static readonly Assembly Application = typeof(Chamados.Application.DependencyInjection).Assembly;
    internal static readonly Assembly Infrastructure = typeof(Chamados.Infrastructure.DependencyInjection).Assembly;
    internal static readonly Assembly Api = typeof(Program).Assembly;

    internal static void AssertSucesso(TestResult resultado) =>
        Assert.True(
            resultado.IsSuccessful,
            "Tipos violando a regra: " + string.Join(", ", resultado.FailingTypeNames ?? []));

    /// <summary>NetArchTest considera sucesso uma seleção vazia; esta guarda evita regras vacuamente verdadeiras.</summary>
    internal static PredicateList NaoVazia(PredicateList selecao, string descricao)
    {
        Assert.True(selecao.GetTypes().Any(), $"A seleção da regra está vazia (regra vacuosa): {descricao}");
        return selecao;
    }

    [Fact]
    public void Domain_nao_depende_de_outra_camada_nem_de_framework() =>
        AssertSucesso(Types.InAssembly(Domain).ShouldNot().HaveDependencyOnAny(
            "Chamados.Application", "Chamados.Infrastructure", "Chamados.Api",
            "Microsoft.EntityFrameworkCore", "Mediator", "FluentValidation", "Microsoft.AspNetCore").GetResult());

    [Fact]
    public void Application_nao_depende_de_Infrastructure_Api_EF_nem_AspNetCore() =>
        AssertSucesso(Types.InAssembly(Application).ShouldNot().HaveDependencyOnAny(
            "Chamados.Infrastructure", "Chamados.Api",
            "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore").GetResult());

    [Fact]
    public void Infrastructure_nao_depende_de_Api() =>
        AssertSucesso(Types.InAssembly(Infrastructure).ShouldNot().HaveDependencyOn("Chamados.Api").GetResult());

    [Fact]
    public void Controllers_nao_dependem_de_Infrastructure() =>
        AssertSucesso(NaoVazia(Types.InAssembly(Api)
            .That().ResideInNamespace("Chamados.Api.Controllers"), "Chamados.Api.Controllers")
            .ShouldNot().HaveDependencyOn("Chamados.Infrastructure").GetResult());
}
