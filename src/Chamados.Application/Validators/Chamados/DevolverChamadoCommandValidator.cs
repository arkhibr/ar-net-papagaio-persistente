using FluentValidation;

namespace Chamados.Application.Validators.Chamados;

/// <summary>
/// Validação sintática (arquitetura/16-validacao-sintatica-vs-invariante.md).
/// internal: descoberto por DI dentro do próprio assembly (arquitetura/01).
/// </summary>
internal sealed class DevolverChamadoCommandValidator : AbstractValidator<DevolverChamadoCommand>
{
    public DevolverChamadoCommandValidator()
    {
        RuleFor(c => c.ChamadoId).NotEmpty();
        RuleFor(c => c.IdempotencyKey).NotEmpty();
    }
}
