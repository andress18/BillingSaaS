using FluentValidation;

namespace BillingSaaS.Application.Tenants.Commands.ActualizarSuscripcionTenant;

public class ActualizarSuscripcionTenantCommandValidator : AbstractValidator<ActualizarSuscripcionTenantCommand>
{
    public ActualizarSuscripcionTenantCommandValidator()
    {
        RuleFor(v => v.TenantId)
            .NotEmpty()
            .WithMessage("El identificador del cliente (TenantId) es obligatorio.");

        RuleFor(v => v.FechaInicio)
            .NotEmpty()
            .WithMessage("La fecha de inicio de suscripción es obligatoria.");

        RuleFor(v => v.FechaVencimiento)
            .NotEmpty()
            .WithMessage("La fecha de vencimiento de suscripción es obligatoria.")
            .GreaterThanOrEqualTo(v => v.FechaInicio)
            .WithMessage("La fecha de vencimiento debe ser igual o posterior a la fecha de inicio.");

        When(v => !string.IsNullOrWhiteSpace(v.Frecuencia), () =>
        {
            RuleFor(v => v.Frecuencia!)
                .Must(f => f.Trim().ToUpperInvariant() is "MENSUAL" or "ANUAL")
                .WithMessage("La frecuencia debe ser 'MENSUAL' o 'ANUAL'.");
        });
    }
}
