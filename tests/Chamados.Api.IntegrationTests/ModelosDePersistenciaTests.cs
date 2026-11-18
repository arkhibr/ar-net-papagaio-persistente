using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chamados.Api.IntegrationTests;

/// <summary>
/// Cada DbContext mapeia só as tabelas do próprio contexto. Os dois vivem no mesmo assembly de
/// Infrastructure, então descobrir configurações "pelo assembly" misturaria os modelos e o
/// EnsureCreated criaria tabelas do Catálogo dentro de chamados.db.
/// </summary>
public sealed class ModelosDePersistenciaTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    // Constrói o host antes de varrer assemblies (o de Infrastructure só carrega aqui).
    public ModelosDePersistenciaTests() => _ = _factory.Services;

    public void Dispose() => _factory.Dispose();

    private string[] Tabelas(Type tipoDoContexto)
    {
        using var scope = _factory.Services.CreateScope();
        var contexto = (DbContext)scope.ServiceProvider.GetRequiredService(tipoDoContexto);
        return contexto.Model.GetEntityTypes()
            .Select(e => e.GetTableName())
            .OfType<string>()
            .Distinct()
            .ToArray();
    }

    [Fact]
    public void ChamadosDbContext_mapeia_so_tabelas_de_Chamados()
    {
        var tabelas = Tabelas(TipoDoContexto("ChamadosDbContext"));

        Assert.NotEmpty(tabelas);
        Assert.All(tabelas, t => Assert.StartsWith("Chamados", t));
    }

    [Fact]
    public void CatalogoDbContext_nao_mapeia_tabelas_de_Chamados()
    {
        var tabelas = Tabelas(TipoDoContexto("CatalogoDbContext"));

        Assert.NotEmpty(tabelas);
        Assert.DoesNotContain(tabelas, t => t.StartsWith("Chamados", StringComparison.Ordinal));
    }

    // Por nome: os DbContexts são internal e mudam de assembly nesta refatoração.
    private Type TipoDoContexto(string nome) =>
        AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a => { try { return a.GetTypes(); } catch { return []; } })
            .Single(t => t.Name == nome && typeof(DbContext).IsAssignableFrom(t));
}
