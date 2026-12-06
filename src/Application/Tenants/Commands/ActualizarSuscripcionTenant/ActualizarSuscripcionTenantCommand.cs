using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ardalis.GuardClauses;
using BillingSaaS.Application.Common.Exceptions;
using BillingSaaS.Application.Common.Interfaces;
using BillingSaaS.Domain.Constants;
using BillingSaaS.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace BillingSaaS.Application.Tenants.Commands.ActualizarSuscripcionTenant;

public record ActualizarSuscripcionTenantCommand : IRequest<ActualizarSuscripcionTenantResponseDto>
{
    public Guid TenantId { get; init; }
    public DateTime FechaInicio { get; init; }
    public DateTime FechaVencimiento { get; init; }
    public int? PlanId { get; init; }
    public string? Frecuencia { get; init; }
    public bool ActivarTenant { get; init; } = true;
}

public record ActualizarSuscripcionTenantResponseDto
{
    public Guid TenantId { get; init; }
    public string NombreOrganizacion { get; init; } = string.Empty;
    public string TenantEstado { get; init; } = string.Empty;
    public int PlanId { get; init; }
    public string PlanCodigo { get; init; } = string.Empty;
    public string PlanNombre { get; init; } = string.Empty;
    public string Frecuencia { get; init; } = string.Empty;
    public string SuscripcionEstado { get; init; } = string.Empty;
    public DateTime FechaInicio { get; init; }
    public DateTime FechaVencimiento { get; init; }
    public int DiasRestantes { get; init; }
    public string Mensaje { get; init; } = string.Empty;
}

public class ActualizarSuscripcionTenantCommandHandler : IRequestHandler<ActualizarSuscripcionTenantCommand, ActualizarSuscripcionTenantResponseDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IIdentityService _identityService;
    private readonly IUser _user;
    private readonly TimeProvider _timeProvider;

    public ActualizarSuscripcionTenantCommandHandler(
        IApplicationDbContext context,
        IIdentityService identityService,
        IUser user,
        TimeProvider timeProvider)
    {
        _context = context;
        _identityService = identityService;
        _user = user;
        _timeProvider = timeProvider;
    }

    public async Task<ActualizarSuscripcionTenantResponseDto> Handle(
        ActualizarSuscripcionTenantCommand request,
        CancellationToken cancellationToken)
    {
        var currentUserId = _user.Id;
        if (string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado.");
        }

        bool isAdmin = await _identityService.IsInRoleAsync(currentUserId, Roles.Administrator);
        if (!isAdmin)
        {
            throw new ForbiddenAccessException();
        }

        var tenant = await _context.Tenants
            .FirstOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken);

        if (tenant == null)
        {
            throw new NotFoundException(nameof(Tenant), request.TenantId.ToString());
        }

        var ahoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var fechaInicioUtc = NormalizarUtc(request.FechaInicio);
        var fechaVencimientoUtc = NormalizarUtc(request.FechaVencimiento);

        if (fechaVencimientoUtc < fechaInicioUtc)
        {
            throw new InvalidOperationException("La fecha de vencimiento no puede ser anterior a la fecha de inicio.");
        }

        var suscripcion = await _context.Suscripciones
            .Include(s => s.Plan)
            .FirstOrDefaultAsync(s => s.TenantId == tenant.Id, cancellationToken);

        Plan? plan;
        if (request.PlanId.HasValue && request.PlanId.Value > 0)
        {
            plan = await _context.Planes
                .FirstOrDefaultAsync(p => p.Id == request.PlanId.Value, cancellationToken);
            Guard.Against.NotFound(request.PlanId.Value, plan);
        }
        else if (suscripcion != null)
        {
            plan = suscripcion.Plan;
        }
        else
        {
            plan = await _context.Planes
                .Where(p => p.Activo)
                .OrderByDescending(p => p.Codigo == "MIGRACION_SISTEMA")
                .ThenBy(p => p.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (plan == null)
            {
                throw new NotFoundException(nameof(Plan), "No existe ningún plan configurado.");
            }
        }

        if (suscripcion == null)
        {
            var frecuencia = string.IsNullOrWhiteSpace(request.Frecuencia)
                ? "ANUAL"
                : request.Frecuencia.Trim().ToUpperInvariant();

            suscripcion = TenantSubscription.Crear(
                tenant.Id,
                plan.Id,
                fechaInicioUtc,
                fechaVencimientoUtc,
                frecuencia,
                diasGracia: 3
            );
            suscripcion.ActualizarVigencia(fechaVencimientoUtc, fechaInicioUtc, ahoraUtc);
            _context.Suscripciones.Add(suscripcion);
        }
        else
        {
            suscripcion.ActualizarPlanYFrecuencia(request.PlanId, request.Frecuencia);
            suscripcion.ActualizarVigencia(fechaVencimientoUtc, fechaInicioUtc, ahoraUtc);
        }

        if (request.ActivarTenant && suscripcion.Estado == "ACTIVO" &&
            (tenant.Estado != TenantEstados.Activo || !tenant.Activo))
        {
            tenant.Activar(ahoraUtc);
        }

        await _context.SaveChangesAsync(cancellationToken);

        int diasRestantes = suscripcion.ObtenerDiasRestantes(ahoraUtc);

        return new ActualizarSuscripcionTenantResponseDto
        {
            TenantId = tenant.Id,
            NombreOrganizacion = tenant.Nombre,
            TenantEstado = tenant.Estado,
            PlanId = plan.Id,
            PlanCodigo = plan.Codigo,
            PlanNombre = plan.Nombre,
            Frecuencia = suscripcion.Frecuencia,
            SuscripcionEstado = suscripcion.Estado,
            FechaInicio = suscripcion.FechaInicio,
            FechaVencimiento = suscripcion.FechaVencimiento,
            DiasRestantes = diasRestantes,
            Mensaje = $"Suscripción de '{tenant.Nombre}' actualizada: vigente del {suscripcion.FechaInicio:dd/MM/yyyy} al {suscripcion.FechaVencimiento:dd/MM/yyyy} ({suscripcion.Estado})."
        };
    }

    private static DateTime NormalizarUtc(DateTime fecha)
    {
        return fecha.Kind switch
        {
            DateTimeKind.Utc => fecha,
            DateTimeKind.Local => fecha.ToUniversalTime(),
            _ => DateTime.SpecifyKind(fecha, DateTimeKind.Utc)
        };
    }
}
