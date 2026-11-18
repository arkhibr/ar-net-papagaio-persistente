namespace Chamados.Application.Routing;

/// <summary>
/// Resolve o contexto dono de um tipo de mensagem pelo namespace em que o tipo é declarado,
/// subindo para o namespace pai até encontrar uma rota registrada.
/// </summary>
public sealed class ModuleRouter
{
    private readonly Dictionary<string, string> _contextoPorNamespace = new(StringComparer.Ordinal);

    public ModuleRouter(IEnumerable<ModuleRoute> rotas)
    {
        foreach (var rota in rotas)
        {
            foreach (var ns in rota.Namespaces)
            {
                if (_contextoPorNamespace.TryGetValue(ns, out var existente) && existente != rota.ModuleKey)
                {
                    throw new InvalidOperationException(
                        $"O namespace '{ns}' foi registrado por dois contextos ('{existente}' e '{rota.ModuleKey}').");
                }

                _contextoPorNamespace[ns] = rota.ModuleKey;
            }
        }
    }

    public string ModuleKeyFor(Type messageType)
    {
        for (var ns = messageType.Namespace; !string.IsNullOrEmpty(ns); ns = Pai(ns))
        {
            if (_contextoPorNamespace.TryGetValue(ns, out var moduleKey))
            {
                return moduleKey;
            }
        }

        throw new InvalidOperationException(
            $"Nenhum contexto registrou o namespace '{messageType.Namespace}' (tipo '{messageType.FullName}'). " +
            "Registre a rota com AddModuleRoute(...) em AddApplication.");
    }

    private static string? Pai(string ns)
    {
        var ponto = ns.LastIndexOf('.');
        return ponto < 0 ? null : ns[..ponto];
    }
}
