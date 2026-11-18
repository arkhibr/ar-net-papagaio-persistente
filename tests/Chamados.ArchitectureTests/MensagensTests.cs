using Xunit;

namespace Chamados.ArchitectureTests;

public class MensagensTests
{
    private static readonly Type[] InterfacesDeMensagem =
        [typeof(Mediator.IRequest<>), typeof(Mediator.ICommand<>), typeof(Mediator.IQuery<>)];

    private static readonly Type[] InterfacesDeHandler =
        [typeof(Mediator.IRequestHandler<,>), typeof(Mediator.ICommandHandler<,>), typeof(Mediator.IQueryHandler<,>)];

    [Fact]
    public void Toda_mensagem_de_Application_tem_handler()
    {
        var tipos = CamadasTests.Application.GetTypes()
            .Where(t => t.Namespace?.StartsWith("Chamados.Application", StringComparison.Ordinal) == true)
            .ToArray();

        var mensagens = tipos.Where(t => t is { IsAbstract: false, IsInterface: false }
            && t.GetInterfaces().Any(i => i.IsGenericType && InterfacesDeMensagem.Contains(i.GetGenericTypeDefinition())));

        var tratadas = tipos
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.IsGenericType && InterfacesDeHandler.Contains(i.GetGenericTypeDefinition()))
            .Select(i => i.GetGenericArguments()[0])
            .ToHashSet();

        Assert.NotEmpty(tratadas);
        Assert.Empty(mensagens.Where(m => !tratadas.Contains(m)).Select(m => m.FullName));
    }

    [Fact]
    public void Handlers_e_validators_continuam_internal()
    {
        var expostos = CamadasTests.Application.GetExportedTypes()
            .Where(t => t.GetInterfaces().Any(i => i.IsGenericType
                && (InterfacesDeHandler.Contains(i.GetGenericTypeDefinition())
                    || i.GetGenericTypeDefinition() == typeof(FluentValidation.IValidator<>))))
            .Select(t => t.FullName);

        Assert.Empty(expostos);
    }
}
