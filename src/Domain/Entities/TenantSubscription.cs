using System;

namespace BillingSaaS.Domain.Entities;

public class TenantSubscription : BaseAuditableEntity
{
    public Guid TenantId { get; private set; }
    public int PlanId { get; private set; }
    public Plan Plan { get; private set; } = null!;

    public DateTime FechaInicio { get; private set; }
    public DateTime FechaVencimiento { get; private set; }
    public string Frecuencia { get; private set; } = "MENSUAL"; // "MENSUAL", "ANUAL"
    public string Estado { get; private set; } = "ACTIVO";      // "ACTIVO", "PERIODO_GRACIA", "VENCIDO", "CANCELADO"
    public int DiasGracia { get; private set; } = 3;

    private TenantSubscription() { }

    public static TenantSubscription Crear(
        Guid tenantId,
        int planId,
        DateTime fechaInicio,
        DateTime fechaVencimiento,
        string frecuencia = "MENSUAL",
        int diasGracia = 3,
        string estado = "ACTIVO")
    {
        return tenantId == Guid.Empty
            ? throw new ArgumentException("El TenantId es obligatorio.", nameof(tenantId))
            : planId <= 0
            ? throw new ArgumentException("El PlanId debe ser válido.", nameof(planId))
            : fechaVencimiento < fechaInicio
            ? throw new ArgumentException("La fecha de vencimiento no puede ser anterior a la fecha de inicio.")
            : new TenantSubscription
        {
            TenantId = tenantId,
            PlanId = planId,
            FechaInicio = fechaInicio,
            FechaVencimiento = fechaVencimiento,
            Frecuencia = frecuencia.Trim().ToUpperInvariant(),
            Estado = string.IsNullOrWhiteSpace(estado) ? "ACTIVO" : estado.Trim().ToUpperInvariant(),
            DiasGracia = Math.Max(0, diasGracia)
        };
    }

    public bool EstaVigente(DateTime fechaUtc)
    {
        return Estado != "CANCELADO" && Estado != "PENDIENTE_PAGO" && Estado != "VENCIDO" && fechaUtc <= FechaVencimiento.AddDays(DiasGracia);
    }

    public bool EstaEnPeriodoGracia(DateTime fechaUtc)
    {
        return Estado != "CANCELADO" && Estado != "PENDIENTE_PAGO" && Estado != "VENCIDO" && fechaUtc > FechaVencimiento && fechaUtc <= FechaVencimiento.AddDays(DiasGracia);
    }

    public int ObtenerDiasRestantes(DateTime fechaUtc)
    {
        var diff = (FechaVencimiento.Date - fechaUtc.Date).TotalDays;
        return Math.Max(0, (int)diff);
    }

    public DateTime ObtenerInicioCicloActual(DateTime fechaUtc)
    {
        if (Frecuencia == "ANUAL")
        {
            // Si es anual, el ciclo inició en FechaInicio o el aniversario más reciente
            var años = fechaUtc.Year - FechaInicio.Year;
            var inicioEsteAño = FechaInicio.AddYears(años);
            return inicioEsteAño <= fechaUtc ? inicioEsteAño : FechaInicio.AddYears(años - 1);
        }

        // Si es mensual, el ciclo inicia en el mismo día del mes correspondiente a FechaInicio
        int diaCiclo = Math.Min(FechaInicio.Day, 28);
        var inicioMes = new DateTime(fechaUtc.Year, fechaUtc.Month, diaCiclo, 0, 0, 0, DateTimeKind.Utc);
        if (inicioMes > fechaUtc)
        {
            inicioMes = inicioMes.AddMonths(-1);
        }
        return inicioMes;
    }

    public void Activar(DateTime fechaActivacion, int diasVigencia = 365)
    {
        FechaInicio = fechaActivacion;
        FechaVencimiento = fechaActivacion.AddDays(Math.Max(1, diasVigencia));
        Estado = "ACTIVO";
    }

    public void Renovar(DateTime nuevaFechaVencimiento)
    {
        if (nuevaFechaVencimiento <= FechaVencimiento)
            throw new ArgumentException("La nueva fecha de vencimiento debe ser posterior a la actual.");

        FechaVencimiento = nuevaFechaVencimiento;
        Estado = "ACTIVO";
    }

    public void ActualizarVigencia(DateTime fechaVencimiento, DateTime? fechaInicio = null, DateTime? fechaReferenciaUtc = null)
    {
        var inicioEfectivo = fechaInicio.HasValue && fechaInicio.Value > DateTime.MinValue
            ? fechaInicio.Value
            : FechaInicio;

        if (fechaVencimiento < inicioEfectivo)
        {
            throw new ArgumentException("La fecha de vencimiento no puede ser anterior a la fecha de inicio.", nameof(fechaVencimiento));
        }

        FechaInicio = inicioEfectivo;
        FechaVencimiento = fechaVencimiento;

        var referenciaUtc = fechaReferenciaUtc ?? DateTime.UtcNow;
        Estado = referenciaUtc <= FechaVencimiento.AddDays(DiasGracia)
            ? "ACTIVO"
            : "VENCIDO";
    }

    public void ActualizarPlanYFrecuencia(int? planId, string? frecuencia)
    {
        if (planId.HasValue)
        {
            if (planId.Value <= 0)
                throw new ArgumentException("El PlanId debe ser válido.", nameof(planId));

            PlanId = planId.Value;
        }

        if (!string.IsNullOrWhiteSpace(frecuencia))
        {
            var freq = frecuencia.Trim().ToUpperInvariant();
            if (freq is not ("MENSUAL" or "ANUAL"))
                throw new ArgumentException("La frecuencia debe ser 'MENSUAL' o 'ANUAL'.", nameof(frecuencia));

            Frecuencia = freq;
        }
    }

    public void ExtenderVigencia(string frecuencia, DateTime fechaActualUtc)
    {
        Frecuencia = frecuencia.Trim().ToUpperInvariant();
        var baseDate = FechaVencimiento > fechaActualUtc ? FechaVencimiento : fechaActualUtc;
        FechaVencimiento = Frecuencia == "ANUAL" ? baseDate.AddYears(1) : baseDate.AddMonths(1);
        Estado = "ACTIVO";
    }

    public void CambiarPlan(int nuevoPlanId, string nuevaFrecuencia, DateTime fechaActualUtc)
    {
        if (nuevoPlanId <= 0)
            throw new ArgumentException("El nuevo PlanId debe ser válido.", nameof(nuevoPlanId));

        PlanId = nuevoPlanId;
        Frecuencia = nuevaFrecuencia.Trim().ToUpperInvariant();
        FechaInicio = fechaActualUtc;
        FechaVencimiento = Frecuencia == "ANUAL" ? fechaActualUtc.AddYears(1) : fechaActualUtc.AddMonths(1);
        Estado = "ACTIVO";
    }

    public void Cancelar()
    {
        Estado = "CANCELADO";
    }

    public void MarcarComoVencido()
    {
        Estado = "VENCIDO";
    }

    public void EstablecerEstado(string nuevoEstado)
    {
        if (string.IsNullOrWhiteSpace(nuevoEstado))
            throw new ArgumentException("El estado no puede estar vacío.", nameof(nuevoEstado));
        Estado = nuevoEstado.Trim().ToUpperInvariant();
    }

    }

