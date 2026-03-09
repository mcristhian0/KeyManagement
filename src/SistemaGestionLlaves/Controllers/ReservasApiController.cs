using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaGestionLlaves.Data;
using SistemaGestionLlaves.Models;
using SistemaGestionLlaves.Security;
using System.Security.Claims;

namespace SistemaGestionLlaves.Controllers
{
    [Route("api/reservas")]
    [ApiController]
    [Authorize(Roles = AppRoles.AdminOrOperador)]
    public class ApiReservasController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ApiReservasController> _logger;

        public ApiReservasController(ApplicationDbContext context, ILogger<ApiReservasController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // DTO para recibir solo los campos que envía el formulario
        public class ReservaDto
        {
            public int IdLlave { get; set; }
            public int IdPersona { get; set; }
            public int IdUsuario { get; set; }
            public DateOnly FechaInicio { get; set; }
            public DateOnly FechaFin { get; set; }
            public bool JornadaCompleta { get; set; } = true;
            public List<int>? IdsTurnos { get; set; }
        }

        [HttpGet("turnos")]
        public async Task<IActionResult> GetTurnos()
        {
            var turnos = await _context.Turnos
                .AsNoTracking()
                .Where(t => t.Estado == "A")
                .OrderBy(t => t.Orden)
                .ThenBy(t => t.Nombre)
                .Select(t => new
                {
                    t.IdTurno,
                    t.Nombre,
                    HoraInicio = t.HoraInicio.ToString("HH:mm"),
                    HoraFin = t.HoraFin.ToString("HH:mm"),
                    t.EsJornadaCompleta,
                    t.Orden
                })
                .ToListAsync();

            return Ok(turnos);
        }

        // 🔹 LISTAR
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] string? estado, [FromQuery] string? q, [FromQuery] DateOnly? fecha)
        {
            var query = _context.Reservas
                .Include(r => r.Llave)
                .Include(r => r.Persona)
                .Include(r => r.ReservaTurnos)
                    .ThenInclude(rt => rt.Turno)
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrEmpty(estado))
                query = query.Where(r => r.Estado == estado);

            if (fecha.HasValue)
            {
                var desdeUtc = DateTime.SpecifyKind(fecha.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
                var hastaUtc = desdeUtc.AddDays(1);

                query = query.Where(r => r.FechaInicio < hastaUtc && r.FechaFin >= desdeUtc);
            }

            if (!string.IsNullOrWhiteSpace(q))
            {
                q = q.Trim();
                var pattern = $"%{q}%";
                var normalizedTerm = NormalizarTextoBusqueda(q);

                query = query.Where(r =>
                    EF.Functions.ILike(r.Persona.Nombres, pattern) ||
                    EF.Functions.ILike(r.Persona.Apellidos, pattern) ||
                    EF.Functions.ILike(r.Persona.Ci, pattern) ||

                    r.Persona.Ci.ToLower().Contains(normalizedTerm) ||
                    r.Persona.Nombres.ToLower()
                        .Replace("á", "a")
                        .Replace("é", "e")
                        .Replace("í", "i")
                        .Replace("ó", "o")
                        .Replace("ú", "u")
                        .Replace("ü", "u")
                        .Replace("ñ", "n")
                        .Contains(normalizedTerm) ||
                    r.Persona.Apellidos.ToLower()
                        .Replace("á", "a")
                        .Replace("é", "e")
                        .Replace("í", "i")
                        .Replace("ó", "o")
                        .Replace("ú", "u")
                        .Replace("ü", "u")
                        .Replace("ñ", "n")
                        .Contains(normalizedTerm)
                );
            }

            var reservas = await query
                .OrderByDescending(r => r.IdReserva)
                .Select(r => new
                {
                    r.IdReserva,
                    r.IdLlave,
                    r.IdPersona,
                    r.IdUsuario,
                    r.FechaInicio,
                    r.FechaFin,
                    r.Estado,
                    Llave = r.Llave != null ? r.Llave.Codigo : null,
                    Persona = r.Persona != null ? r.Persona.NombreCompleto : null,
                    PersonaCi = r.Persona != null ? r.Persona.Ci : null,
                    Turnos = r.ReservaTurnos
                        .OrderBy(rt => rt.Fecha)
                        .ThenBy(rt => rt.IdTurno)
                        .Select(rt => new
                        {
                            rt.IdTurno,
                            rt.Fecha,
                            NombreTurno = rt.Turno.Nombre,
                            rt.Turno.EsJornadaCompleta
                        })
                        .ToList()
                })
                .ToListAsync();

            return Ok(reservas);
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

        // 🔹 CREAR RESERVA
        [HttpPost]
        public async Task<IActionResult> Crear([FromBody] ReservaDto dto)
        {
            if (dto.IdLlave == 0 || dto.IdPersona == 0)
                return BadRequest(new { exito = false, mensaje = "Seleccione una llave y una persona." });

            if (dto.FechaFin < dto.FechaInicio)
                return BadRequest(new { exito = false, mensaje = "La fecha fin debe ser mayor o igual a la fecha inicio." });

            var turnoJornadaCompleta = await _context.Turnos
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Estado == "A" && t.EsJornadaCompleta);

            if (turnoJornadaCompleta == null)
                return BadRequest(new { exito = false, mensaje = "No existe el turno de jornada completa configurado." });

            HashSet<int> turnosSolicitados;

            if (dto.JornadaCompleta)
            {
                turnosSolicitados = new HashSet<int> { turnoJornadaCompleta.IdTurno };
            }
            else
            {
                var idsSolicitados = dto.IdsTurnos?
                    .Where(id => id > 0)
                    .Distinct()
                    .ToHashSet() ?? new HashSet<int>();

                if (idsSolicitados.Count == 0)
                    return BadRequest(new { exito = false, mensaje = "Seleccione al menos un turno." });

                var turnosValidos = await _context.Turnos
                    .AsNoTracking()
                    .Where(t => t.Estado == "A" && !t.EsJornadaCompleta && idsSolicitados.Contains(t.IdTurno))
                    .Select(t => t.IdTurno)
                    .ToListAsync();

                if (turnosValidos.Count != idsSolicitados.Count)
                    return BadRequest(new { exito = false, mensaje = "Uno o más turnos seleccionados no son válidos." });

                turnosSolicitados = turnosValidos.ToHashSet();
            }

            var fechasSolicitadas = EnumerarFechas(dto.FechaInicio, dto.FechaFin).ToList();

            var fechaInicioUtc = DateTime.SpecifyKind(dto.FechaInicio.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            var fechaFinUtc = DateTime.SpecifyKind(dto.FechaFin.ToDateTime(new TimeOnly(23, 59, 59)), DateTimeKind.Utc);

            var reservasExistentes = await _context.Reservas
                .AsNoTracking()
                .Include(r => r.ReservaTurnos)
                .Where(r => r.IdLlave == dto.IdLlave &&
                            r.Estado != "X" &&
                            r.FechaInicio <= fechaFinUtc &&
                            r.FechaFin >= fechaInicioUtc)
                .ToListAsync();

            foreach (var existente in reservasExistentes)
            {
                var turnosPorFecha = ObtenerTurnosPorFecha(
                    existente,
                    turnoJornadaCompleta.IdTurno);

                foreach (var fecha in fechasSolicitadas)
                {
                    if (!turnosPorFecha.TryGetValue(fecha, out var turnosExistentes) || turnosExistentes.Count == 0)
                        continue;

                    var existeJornadaCompleta = turnosExistentes.Contains(turnoJornadaCompleta.IdTurno);

                    if (dto.JornadaCompleta || existeJornadaCompleta || turnosExistentes.Overlaps(turnosSolicitados))
                    {
                        return BadRequest(new
                        {
                            exito = false,
                            mensaje = $"La llave ya está reservada para el día {fecha:dd/MM/yyyy} en uno de los turnos seleccionados."
                        });
                    }
                }
            }

            var model = new Reserva
            {
                IdLlave = dto.IdLlave,
                IdPersona = dto.IdPersona,
                IdUsuario = dto.IdUsuario > 0 ? dto.IdUsuario : 1,
                FechaInicio = fechaInicioUtc,
                FechaFin = fechaFinUtc,
                Estado = "P"
            };

            foreach (var fecha in fechasSolicitadas)
            {
                foreach (var idTurno in turnosSolicitados)
                {
                    model.ReservaTurnos.Add(new ReservaTurno
                    {
                        Fecha = fecha,
                        IdTurno = idTurno
                    });
                }
            }

            _context.Reservas.Add(model);
            await _context.SaveChangesAsync();

            await RegistrarAuditoriaAsync(
                tablaAfectada: "Reserva",
                operacion: "INSERT",
                idRegistro: model.IdReserva,
                idUsuario: model.IdUsuario,
                datosAnteriores: null,
                datosNuevos: $"{{\"id_reserva\":{model.IdReserva},\"id_llave\":{model.IdLlave},\"id_persona\":{model.IdPersona},\"estado\":\"P\"}}");

            return Ok(new { exito = true, mensaje = "Reserva creada correctamente." });
        }

        // 🔹 CONFIRMAR
        [HttpPatch("{id}/confirmar")]
        public async Task<IActionResult> Confirmar(int id)
        {
            var reserva = await _context.Reservas.FindAsync(id);
            if (reserva == null)
                return NotFound(new { exito = false, mensaje = "La reserva no existe." });

            if (reserva.Estado != "P")
                return BadRequest(new { exito = false, mensaje = "Solo reservas pendientes pueden confirmarse." });

            var estadoAnterior = reserva.Estado;
            reserva.Estado = "C";
            await _context.SaveChangesAsync();

            await RegistrarAuditoriaAsync(
                tablaAfectada: "Reserva",
                operacion: "UPDATE",
                idRegistro: reserva.IdReserva,
                idUsuario: ObtenerIdUsuarioSesion() ?? reserva.IdUsuario,
                datosAnteriores: $"{{\"estado\":\"{estadoAnterior}\"}}",
                datosNuevos: "{\"estado\":\"C\"}");

            return Ok(new { exito = true, mensaje = "Reserva confirmada." });
        }

        // 🔹 CANCELAR
        [HttpPatch("{id}/cancelar")]
        public async Task<IActionResult> Cancelar(int id)
        {
            var reserva = await _context.Reservas.FindAsync(id);
            if (reserva == null)
                return NotFound(new { exito = false, mensaje = "La reserva no existe." });

            if (reserva.Estado == "X")
                return Ok(new { exito = true, mensaje = "La reserva ya estaba cancelada." });

            var estadoAnterior = reserva.Estado;
            reserva.Estado = "X";
            await _context.SaveChangesAsync();

            await RegistrarAuditoriaAsync(
                tablaAfectada: "Reserva",
                operacion: "UPDATE",
                idRegistro: reserva.IdReserva,
                idUsuario: ObtenerIdUsuarioSesion() ?? reserva.IdUsuario,
                datosAnteriores: $"{{\"estado\":\"{estadoAnterior}\"}}",
                datosNuevos: "{\"estado\":\"X\"}");

            return Ok(new { exito = true, mensaje = "Reserva cancelada." });
        }

        private static IEnumerable<DateOnly> EnumerarFechas(DateOnly inicio, DateOnly fin)
        {
            for (var fecha = inicio; fecha <= fin; fecha = fecha.AddDays(1))
                yield return fecha;
        }

        private static Dictionary<DateOnly, HashSet<int>> ObtenerTurnosPorFecha(Reserva reserva, int idTurnoJornadaCompleta)
        {
            var resultado = new Dictionary<DateOnly, HashSet<int>>();

            if (reserva.ReservaTurnos.Count > 0)
            {
                foreach (var detalle in reserva.ReservaTurnos)
                {
                    if (!resultado.TryGetValue(detalle.Fecha, out var turnos))
                    {
                        turnos = new HashSet<int>();
                        resultado[detalle.Fecha] = turnos;
                    }

                    turnos.Add(detalle.IdTurno);
                }

                return resultado;
            }

            var fechaInicio = DateOnly.FromDateTime(reserva.FechaInicio);
            var fechaFin = DateOnly.FromDateTime(reserva.FechaFin);

            foreach (var fecha in EnumerarFechas(fechaInicio, fechaFin))
            {
                resultado[fecha] = new HashSet<int> { idTurnoJornadaCompleta };
            }

            return resultado;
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
                _context.Auditorias.Add(new Auditoria
                {
                    TablaAfectada = tablaAfectada,
                    Operacion = operacion,
                    IdRegistro = idRegistro,
                    IdUsuario = idUsuario,
                    FechaHora = DateTime.UtcNow,
                    DatosAnteriores = datosAnteriores,
                    DatosNuevos = datosNuevos
                });

                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo registrar auditoría para {Tabla} ({Operacion}).", tablaAfectada, operacion);
            }
        }
    }
}