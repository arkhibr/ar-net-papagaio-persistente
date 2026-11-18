namespace Chamados.Application.Routing;

/// <summary>
/// Declaração dos namespaces de mensagem que pertencem a um contexto (Chamados, Catalogo). É a
/// partir disto que os pipeline behaviors descobrem qual IUnitOfWork, IIdempotencyStore e
/// IAuthorizationContext usar para uma mensagem. Um namespace cobre também os namespaces filhos.
/// </summary>
public sealed record ModuleRoute(string ModuleKey, IReadOnlyCollection<string> Namespaces);
