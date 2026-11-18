
namespace Chamados.Application.Interfaces.Catalogo;

/// <summary>Equipes de atendimento. Mesma divisão leitura/escrita de ICategoriaDeServicoRepository.</summary>
public interface IEquipeRepository
{
    Task<IReadOnlyList<EquipeDto>> ListarComMembrosAsync(CancellationToken cancellationToken);

    Task<bool> ExisteAsync(Guid equipeId, CancellationToken cancellationToken);

    Task AdicionarAsync(Equipe equipe, CancellationToken cancellationToken);

    Task<Equipe?> ObterParaEscritaAsync(Guid equipeId, CancellationToken cancellationToken);
}
