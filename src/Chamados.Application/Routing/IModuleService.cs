namespace Chamados.Application.Routing;

/// <summary>
/// Porta que entrega a implementação de <typeparamref name="T"/> do contexto dono de uma mensagem
/// (ex.: o IUnitOfWork de Chamados para um Command de Chamados, o de Catalogo para um Command de
/// Catalogo). Cada contexto registra as próprias implementações das portas de Application.Interfaces como
/// serviço keyed pela chave do módulo; nenhuma porta de Application.Interfaces é registrada sem chave, então
/// o segundo contexto com escrita nunca herda silenciosamente o DbContext do primeiro.
///
/// Os behaviors recebem esta porta por construtor. A resolução dinâmica
/// por chave fica concentrada em ModuleService&lt;T&gt;, o único ponto que conversa com o
/// container — ver Nota de aplicação em achados.md (M11/P1).
/// </summary>
public interface IModuleService<out T>
    where T : notnull
{
    T For(Type messageType);
}
