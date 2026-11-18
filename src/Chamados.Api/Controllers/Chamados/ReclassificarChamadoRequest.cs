using Chamados.Application.Commands.Chamados;
using Chamados.Application.Queries.Chamados;
using Chamados.Application.Interfaces.Chamados;

namespace Chamados.Api.Controllers.Chamados;

/// <summary>Corpo de POST /api/v1/chamados/{id}/reclassificar. ChamadoId vem da rota.</summary>
public sealed record ReclassificarChamadoRequest(PrioridadeChamado NovaPrioridade);
