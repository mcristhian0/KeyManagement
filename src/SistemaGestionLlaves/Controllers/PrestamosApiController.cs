using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaGestionLlaves.Data;
using SistemaGestionLlaves.Models;
using SistemaGestionLlaves.Security;
using System.Security.Claims;

namespace SistemaGestionLlaves.Controllers;

// ─────────────────────────────────────────────────────────────
//  DTOs de entrada
// ─────────────────────────────────────────────────────────────

/// <summary>Cuerpo para crear un préstamo.</summary>
public record PrestamoRequest(
    int IdLlave,
    int IdPersona,
    int IdUsuario,
    DateTime? FechaHoraDevolucionEsperada,
    string? ModoDevolucion,
    string? HoraDevolucion,
    int? IdTurno,
    int? ClienteUtcOffsetMinutos,
    string? Observaciones
);

// ─────────────────────────────────────────────────────────────
//  Controlador
// ─────────────────────────────────────────────────────────────

/// <summary>
/// API REST para la gestión de Préstamos.
/// Base URL: /api/prestamos
/// </summary>
[ApiController]
[Route("api/prestamos")]
[Produces("application/json")]
[Authorize(Roles = AppRoles.AdminOrOperador)]
public class PrestamosApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<PrestamosApiController> _logger;

    public PrestamosApiController(ApplicationDbContext db, ILogger<PrestamosApiController> logger)
    {
        _db = db;
        _logger = logger;
    }

    // ── GET /api/prestamos/turnos ──────────────────────────
    /// <summary>
    /// Retorna turnos activos para préstamos (excluye jornada completa).
    /// </summary>
    [HttpGet("turnos")]
    public async Task<IActionResult> GetTurnos()
    {
        var turnos = await _db.Turnos
            .AsNoTracking()
            .Where(t => t.Estado == "A" && !t.EsJornadaCompleta)
            .OrderBy(t => t.Orden)
            .ThenBy(t => t.Nombre)
            .Select(t => new
            {
                t.IdTurno,
                t.Nombre,
                HoraInicio = t.HoraInicio.ToString("HH:mm"),
                HoraFin = t.HoraFin.ToString("HH:mm")
            })
            .ToListAsync();

        return Ok(turnos);
    }

    // ── GET /api/prestamos ───────────────────────────────────
    /// <summary>
    /// Retorna la lista de préstamos con Llave y Persona incluidos.
    /// Parámetros opcionales: estado (A/D/V/C), q (persona/CI/ambiente/llave), fecha (yyyy-MM-dd).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? estado, [FromQuery] string? q, [FromQuery] DateOnly? fecha)
    {
        var query = _db.Prestamos
            .Include(p => p.Llave)
                .ThenInclude(l => l.Ambiente)
            .Include(p => p.Persona)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(estado))
            query = query.Where(p => p.Estado == estado.ToUpper());

        if (fecha.HasValue)
        {
            var desdeUtc = DateTime.SpecifyKind(fecha.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            var hastaUtc = desdeUtc.AddDays(1);

            query = query.Where(p => p.FechaHoraPrestamo >= desdeUtc && p.FechaHoraPrestamo < hastaUtc);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            var pattern = $"%{q}%";
            var normalizedTerm = NormalizarTextoBusqueda(q);

            query = query.Where(p =>
                EF.Functions.ILike(p.Persona.Nombres, pattern) ||
                EF.Functions.ILike(p.Persona.Apellidos, pattern) ||
                EF.Functions.ILike(p.Persona.Ci, pattern) ||
                EF.Functions.ILike(p.Llave.Codigo, pattern) ||
                (p.Llave.Ambiente != null && EF.Functions.ILike(p.Llave.Ambiente.Nombre, pattern)) ||

                p.Persona.Ci.ToLower().Contains(normalizedTerm) ||
                p.Persona.Nombres.ToLower()
                    .Replace("á", "a")
                    .Replace("é", "e")
                    .Replace("í", "i")
                    .Replace("ó", "o")
                    .Replace("ú", "u")
                    .Replace("ü", "u")
                    .Replace("ñ", "n")
                    .Contains(normalizedTerm) ||
                p.Persona.Apellidos.ToLower()
                    .Replace("á", "a")
                    .Replace("é", "e")
                    .Replace("í", "i")
                    .Replace("ó", "o")
                    .Replace("ú", "u")
                    .Replace("ü", "u")
                    .Replace("ñ", "n")
                    .Contains(normalizedTerm) ||
                (p.Llave.Ambiente != null &&
                    p.Llave.Ambiente.Nombre.ToLower()
                        .Replace("á", "a")
                        .Replace("é", "e")
                        .Replace("í", "i")
                        .Replace("ó", "o")
                        .Replace("ú", "u")
                        .Replace("ü", "u")
                        .Replace("ñ", "n")
                        .Contains(normalizedTerm))
            );
        }

        var prestamos = await query
            .OrderByDescending(p => p.FechaHoraPrestamo)
            .Select(p => new
            {
                p.IdPrestamo,
                p.IdLlave,
                p.IdPersona,
                p.IdUsuario,
                p.FechaHoraPrestamo,
                p.FechaHoraDevolucionEsperada,
                p.FechaHoraDevolucionReal,
                p.Estado,
                p.Observaciones,
                Llave = new
                {
                    p.Llave.IdLlave,
                    p.Llave.Codigo,
                    p.Llave.Estado,
                    Ambiente = p.Llave.Ambiente != null ? p.Llave.Ambiente.Nombre : null
                },
                Persona = new
                {
                    p.Persona.IdPersona,
                    p.Persona.Ci,
                    Nombre = $"{p.Persona.Nombres} {p.Persona.Apellidos}"
                }
            })
            .ToListAsync();

        return Ok(prestamos);
    }

    private static string NormalizarTextoBusqueda(string texto)
    {
        return (texto ?? string.Empty)
            .Trim()
            .ToLowerInvariant()
            .Replace("á", "a")
            .Replace("é", "e")
            .Replace("í", "i")
            .Replace("ó", "o")
            .Replace("ú", "u")
            .Replace("ü", "u")
            .Replace("ñ", "n");
    }

    // ── GET /api/prestamos/{id} ──────────────────────────────
    /// <summary>
    /// Retorna el detalle de un préstamo por su Id.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var prestamo = await _db.Prestamos
            .Include(p => p.Llave).ThenInclude(l => l.Ambiente)
            .Include(p => p.Persona)
            .Include(p => p.Usuario).ThenInclude(u => u.Persona)
            .FirstOrDefaultAsync(p => p.IdPrestamo == id);

        if (prestamo == null)
            return NotFound(new ApiResponse(false, $"Préstamo con Id={id} no encontrado."));

        var resultado = new
        {
            prestamo.IdPrestamo,
            prestamo.IdLlave,
            prestamo.IdPersona,
            prestamo.IdUsuario,
            prestamo.FechaHoraPrestamo,
            prestamo.FechaHoraDevolucionEsperada,
            prestamo.FechaHoraDevolucionReal,
            prestamo.Estado,
            prestamo.Observaciones,
            Llave = new
            {
                prestamo.Llave.IdLlave,
                prestamo.Llave.Codigo,
                prestamo.Llave.Estado,
                Ambiente = prestamo.Llave.Ambiente == null ? null : new
                {
                    prestamo.Llave.Ambiente.IdAmbiente,
                    prestamo.Llave.Ambiente.Nombre
                }
            },
            Persona = new
            {
                prestamo.Persona.IdPersona,
                prestamo.Persona.Ci,
                Nombre = $"{prestamo.Persona.Nombres} {prestamo.Persona.Apellidos}"
            },
            Operador = new
            {
                prestamo.Usuario.IdUsuario,
                Nombre = $"{prestamo.Usuario.Persona.Nombres} {prestamo.Usuario.Persona.Apellidos}"
            }
        };

        return Ok(resultado);
    }

    // ── POST /api/prestamos ──────────────────────────────────
    /// <summary>
    /// Crea un nuevo préstamo.
    /// Reglas: la llave debe estar Disponible (D) y no tener préstamo Activo (A).
    /// Cambia Llave.Estado a "P" y registra el préstamo con Estado="A".
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] PrestamoRequest dto)
    {
        // Validaciones básicas
        if (dto.IdLlave <= 0)
            return BadRequest(new ApiResponse(false, "El Id de llave es obligatorio."));

        if (dto.IdPersona <= 0)
            return BadRequest(new ApiResponse(false, "El Id de persona es obligatorio."));

        if (dto.IdUsuario <= 0)
            return BadRequest(new ApiResponse(false, "El Id de usuario (operador) es obligatorio."));

        var ahoraUtc = DateTime.UtcNow;

        var (fechaEsperadaValida, fechaHoraDevolucionEsperada, mensajeValidacion) =
            await ResolverFechaHoraDevolucionEsperadaUtcAsync(dto, ahoraUtc);

        if (!fechaEsperadaValida)
            return BadRequest(new ApiResponse(false, mensajeValidacion));

        // Verificar que la llave existe
        var llave = await _db.Llaves.FindAsync(dto.IdLlave);
        if (llave == null)
            return NotFound(new ApiResponse(false, $"Llave con Id={dto.IdLlave} no encontrada."));

        // Regla 1: no se puede prestar una llave inactiva
        if (llave.Estado == "I")
            return UnprocessableEntity(new ApiResponse(false,
                $"La llave '{llave.Codigo}' no está disponible (estado actual: {llave.Estado})."));

        // Si ya figura prestada, bloquear inmediatamente.
        if (llave.Estado == "P")
            return UnprocessableEntity(new ApiResponse(false,
                $"La llave '{llave.Codigo}' ya se encuentra prestada."));

        // Regla 2: no debe existir préstamo activo para esa llave
        bool tienePrestamoActivo = await _db.Prestamos
            .AnyAsync(p => p.IdLlave == dto.IdLlave && p.Estado == "A");
        if (tienePrestamoActivo)
            return UnprocessableEntity(new ApiResponse(false,
                $"La llave '{llave.Codigo}' ya tiene un préstamo activo."));

        // Regla 3: validar conflicto con reservas por fecha/turno.
        var offsetMinutos = dto.ClienteUtcOffsetMinutos ?? 0;
        var fechaFinPrestamoUtc = fechaHoraDevolucionEsperada ?? ahoraUtc;

        var conflictoReserva = await ObtenerConflictoReservaAsync(
            dto.IdLlave,
            ahoraUtc,
            fechaFinPrestamoUtc,
            offsetMinutos);

        if (conflictoReserva is not null)
        {
            return UnprocessableEntity(new ApiResponse(false,
                $"La llave '{llave.Codigo}' ya está reservada para el día {conflictoReserva.Fecha:dd/MM/yyyy} en el turno '{conflictoReserva.Turno}'."));
        }

        // Verificar que la persona existe
        var persona = await _db.Personas.FindAsync(dto.IdPersona);
        if (persona == null)
            return NotFound(new ApiResponse(false, $"Persona con Id={dto.IdPersona} no encontrada."));

        // Verificar que el usuario (operador) existe
        bool usuarioExiste = await _db.Usuarios.AnyAsync(u => u.IdUsuario == dto.IdUsuario);
        if (!usuarioExiste)
            return NotFound(new ApiResponse(false, $"Usuario con Id={dto.IdUsuario} no encontrado."));

        // Crear préstamo
        var prestamo = new Prestamo
        {
            IdLlave                    = dto.IdLlave,
            IdPersona                  = dto.IdPersona,
            IdUsuario                  = dto.IdUsuario,
            FechaHoraPrestamo          = ahoraUtc,
            FechaHoraDevolucionEsperada = fechaHoraDevolucionEsperada,
            Estado                     = "A",
            Observaciones              = dto.Observaciones?.Trim()
        };

        // Cambiar estado de la llave
        llave.Estado = "P";

        _db.Prestamos.Add(prestamo);
        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Préstamo creado: Id={Id}, Llave={Llave}, Persona={Persona}",
            prestamo.IdPrestamo, llave.Codigo, dto.IdPersona);

        await RegistrarAuditoriaAsync(
            tablaAfectada: "Prestamo",
            operacion: "INSERT",
            idRegistro: prestamo.IdPrestamo,
            idUsuario: dto.IdUsuario,
            datosAnteriores: null,
            datosNuevos: $"{{\"id_prestamo\":{prestamo.IdPrestamo},\"id_llave\":{dto.IdLlave},\"id_persona\":{dto.IdPersona},\"estado\":\"A\"}}");

        return CreatedAtAction(nameof(GetById), new { id = prestamo.IdPrestamo },
            new ApiResponse(true, "Préstamo registrado exitosamente.",
                new { prestamo.IdPrestamo, prestamo.Estado }));
    }

    // ── PATCH /api/prestamos/{id}/devolver ───────────────────
    /// <summary>
    /// Registra la devolución de un préstamo activo.
    /// Solo se permite si Estado == "A".
    /// Cambia Llave.Estado a "D".
    /// </summary>
    [HttpPatch("{id:int}/devolver")]
    public async Task<IActionResult> Devolver(int id)
    {
        var prestamo = await _db.Prestamos
            .Include(p => p.Llave)
            .FirstOrDefaultAsync(p => p.IdPrestamo == id);

        if (prestamo == null)
            return NotFound(new ApiResponse(false, $"Préstamo con Id={id} no encontrado."));

        // No permitir si ya está devuelto o cancelado
        if (prestamo.Estado == "D")
            return UnprocessableEntity(new ApiResponse(false,
                "El préstamo ya fue devuelto."));

        if (prestamo.Estado == "C")
            return UnprocessableEntity(new ApiResponse(false,
                "No se puede devolver un préstamo cancelado."));

        // Solo si está activo
        if (prestamo.Estado != "A")
            return UnprocessableEntity(new ApiResponse(false,
                $"El préstamo no está en estado Activo (estado actual: {prestamo.Estado})."));

        var estadoAnterior = prestamo.Estado;
        prestamo.FechaHoraDevolucionReal = DateTime.UtcNow;
        prestamo.Estado                  = "D";
        prestamo.Llave.Estado            = "D";

        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Préstamo devuelto: Id={Id}, Llave={Llave}",
            prestamo.IdPrestamo, prestamo.Llave.Codigo);

        await RegistrarAuditoriaAsync(
            tablaAfectada: "Prestamo",
            operacion: "UPDATE",
            idRegistro: prestamo.IdPrestamo,
            idUsuario: ObtenerIdUsuarioSesion() ?? prestamo.IdUsuario,
            datosAnteriores: $"{{\"estado\":\"{estadoAnterior}\"}}",
            datosNuevos: $"{{\"estado\":\"D\",\"fecha_devolucion_real\":\"{prestamo.FechaHoraDevolucionReal:O}\"}}");

        return Ok(new ApiResponse(true, "Devolución registrada exitosamente.",
            new { prestamo.IdPrestamo, prestamo.Estado, prestamo.FechaHoraDevolucionReal }));
    }

    private sealed class BloqueReservaTurno
    {
        public DateTime InicioLocal { get; init; }
        public DateTime FinLocal { get; init; }
        public DateOnly Fecha { get; init; }
        public string Turno { get; init; } = string.Empty;
    }

    private sealed class ConflictoReservaInfo
    {
        public DateOnly Fecha { get; init; }
        public string Turno { get; init; } = string.Empty;
    }

    private async Task<ConflictoReservaInfo?> ObtenerConflictoReservaAsync(
        int idLlave,
        DateTime inicioPrestamoUtc,
        DateTime finPrestamoUtc,
        int offsetMinutos)
    {
        var inicioLocal = inicioPrestamoUtc.AddMinutes(-offsetMinutos);
        var finLocal = finPrestamoUtc.AddMinutes(-offsetMinutos);

        if (finLocal <= inicioLocal)
        {
            return null;
        }

        var reservasActivas = await _db.Reservas
            .AsNoTracking()
            .Include(r => r.ReservaTurnos)
                .ThenInclude(rt => rt.Turno)
            .Where(r => r.IdLlave == idLlave && (r.Estado == "P" || r.Estado == "C"))
            .ToListAsync();

        foreach (var reserva in reservasActivas)
        {
            var bloques = ConstruirBloquesReservaLocal(reserva, offsetMinutos);

            var conflicto = bloques
                .OrderBy(b => b.InicioLocal)
                .FirstOrDefault(b => inicioLocal < b.FinLocal && finLocal > b.InicioLocal);

            if (conflicto is not null)
            {
                return new ConflictoReservaInfo
                {
                    Fecha = conflicto.Fecha,
                    Turno = conflicto.Turno
                };
            }
        }

        return null;
    }

    private static List<BloqueReservaTurno> ConstruirBloquesReservaLocal(Reserva reserva, int offsetMinutos)
    {
        var bloques = new List<BloqueReservaTurno>();

        if (reserva.ReservaTurnos.Any())
        {
            foreach (var detalle in reserva.ReservaTurnos)
            {
                if (detalle.Turno is null)
                {
                    continue;
                }

                var nombreTurno = string.IsNullOrWhiteSpace(detalle.Turno.Nombre)
                    ? "Turno"
                    : detalle.Turno.Nombre;
                var inicioLocal = DateTime.SpecifyKind(
                    detalle.Fecha.ToDateTime(detalle.Turno.HoraInicio),
                    DateTimeKind.Unspecified);
                var finLocal = DateTime.SpecifyKind(
                    detalle.Fecha.ToDateTime(detalle.Turno.HoraFin),
                    DateTimeKind.Unspecified);

                if (finLocal <= inicioLocal)
                {
                    finLocal = inicioLocal.AddMinutes(1);
                }

                bloques.Add(new BloqueReservaTurno
                {
                    InicioLocal = inicioLocal,
                    FinLocal = finLocal,
                    Fecha = detalle.Fecha,
                    Turno = nombreTurno
                });
            }

            return bloques;
        }

        var inicioUtc = reserva.FechaInicio.Kind == DateTimeKind.Utc
            ? reserva.FechaInicio
            : DateTime.SpecifyKind(reserva.FechaInicio, DateTimeKind.Utc);
        var finUtc = reserva.FechaFin.Kind == DateTimeKind.Utc
            ? reserva.FechaFin
            : DateTime.SpecifyKind(reserva.FechaFin, DateTimeKind.Utc);

        var inicioLocalReserva = inicioUtc.AddMinutes(-offsetMinutos);
        var finLocalReserva = finUtc.AddMinutes(-offsetMinutos);

        var fechaInicio = DateOnly.FromDateTime(inicioLocalReserva);
        var fechaFin = DateOnly.FromDateTime(finLocalReserva);

        for (var fecha = fechaInicio; fecha <= fechaFin; fecha = fecha.AddDays(1))
        {
            var inicioLocal = DateTime.SpecifyKind(fecha.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
            var finLocal = DateTime.SpecifyKind(fecha.ToDateTime(new TimeOnly(23, 59, 59)), DateTimeKind.Unspecified);

            bloques.Add(new BloqueReservaTurno
            {
                InicioLocal = inicioLocal,
                FinLocal = finLocal,
                Fecha = fecha,
                Turno = "Jornada completa"
            });
        }

        return bloques;
    }

    private async Task<(bool EsValida, DateTime? FechaHoraEsperadaUtc, string Mensaje)> ResolverFechaHoraDevolucionEsperadaUtcAsync(
        PrestamoRequest dto,
        DateTime ahoraUtc)
    {
        var modo = (dto.ModoDevolucion ?? string.Empty).Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(modo))
        {
            if (!dto.FechaHoraDevolucionEsperada.HasValue)
            {
                return (false, null,
                    "Debe seleccionar una devolución estimada por hora o por turno.");
            }

            var legacy = dto.FechaHoraDevolucionEsperada.Value;
            var legacyUtc = legacy.Kind switch
            {
                DateTimeKind.Utc => legacy,
                DateTimeKind.Local => legacy.ToUniversalTime(),
                _ => DateTime.SpecifyKind(legacy, DateTimeKind.Utc)
            };

            if (legacyUtc <= ahoraUtc)
            {
                return (false, null,
                    "La fecha de devolución esperada debe ser posterior a la fecha actual.");
            }

            return (true, legacyUtc, string.Empty);
        }

        var offset = dto.ClienteUtcOffsetMinutos ?? 0;
        if (offset < -720 || offset > 840)
        {
            return (false, null,
                "No se pudo determinar la zona horaria del cliente.");
        }

        var ahoraLocal = ahoraUtc.AddMinutes(-offset);
        var fechaLocal = ahoraLocal.Date;
        DateTime fechaEsperadaLocal;

        if (modo == "hora")
        {
            if (string.IsNullOrWhiteSpace(dto.HoraDevolucion) ||
                !TimeOnly.TryParse(dto.HoraDevolucion, out var horaDevolucion))
            {
                return (false, null,
                    "Debe seleccionar una hora válida de devolución estimada.");
            }

            fechaEsperadaLocal = DateTime.SpecifyKind(
                fechaLocal.Add(horaDevolucion.ToTimeSpan()),
                DateTimeKind.Unspecified);
        }
        else if (modo == "turno")
        {
            if (!dto.IdTurno.HasValue || dto.IdTurno.Value <= 0)
            {
                return (false, null,
                    "Debe seleccionar un turno válido para el préstamo.");
            }

            var turno = await _db.Turnos
                .AsNoTracking()
                .FirstOrDefaultAsync(t =>
                    t.IdTurno == dto.IdTurno.Value &&
                    t.Estado == "A" &&
                    !t.EsJornadaCompleta);

            if (turno == null)
            {
                return (false, null,
                    "El turno seleccionado no es válido o está inactivo.");
            }

            fechaEsperadaLocal = DateTime.SpecifyKind(
                fechaLocal.Add(turno.HoraFin.ToTimeSpan()),
                DateTimeKind.Unspecified);
        }
        else
        {
            return (false, null,
                "El modo de devolución debe ser 'hora' o 'turno'.");
        }

        if (fechaEsperadaLocal <= ahoraLocal)
        {
            return (false, null,
                "La devolución estimada debe ser posterior a la hora actual del día.");
        }

        var fechaEsperadaUtc = DateTime.SpecifyKind(
            fechaEsperadaLocal.AddMinutes(offset),
            DateTimeKind.Utc);

        return (true, fechaEsperadaUtc, string.Empty);
    }

    private int? ObtenerIdUsuarioSesion()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var idUsuario) ? idUsuario : (int?)null;
    }

    private async Task RegistrarAuditoriaAsync(
        string tablaAfectada,
        string operacion,
        int? idRegistro,
        int? idUsuario,
        string? datosAnteriores,
        string? datosNuevos)
    {
        try
        {
            _db.Auditorias.Add(new Auditoria
            {
                TablaAfectada = tablaAfectada,
                Operacion = operacion,
                IdRegistro = idRegistro,
                IdUsuario = idUsuario,
                FechaHora = DateTime.UtcNow,
                DatosAnteriores = datosAnteriores,
                DatosNuevos = datosNuevos
            });

            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo registrar auditoría para {Tabla} ({Operacion}).", tablaAfectada, operacion);
        }
    }
}
