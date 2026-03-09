using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SistemaGestionLlaves.Data;
using SistemaGestionLlaves.Security;
using System.Security.Claims;

namespace SistemaGestionLlaves.Controllers;

[Authorize(Roles = AppRoles.AdminOrSupervisor)]
public class ReportesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly string _nombreSistema;
    private readonly byte[]? _logoPdf;

    private sealed class ReservaReporteItem
    {
        public int IdReserva { get; set; }
        public string Persona { get; set; } = string.Empty;
        public string Llave { get; set; } = string.Empty;
        public string Ambiente { get; set; } = "-";
        public DateTime FechaInicio { get; set; }
        public DateTime FechaFin { get; set; }
        public string Estado { get; set; } = string.Empty;
    }

    private sealed class PrestamoReporteItem
    {
        public int IdPrestamo { get; set; }
        public string Persona { get; set; } = string.Empty;
        public string Llave { get; set; } = string.Empty;
        public string Ambiente { get; set; } = "-";
        public DateTime FechaHoraPrestamo { get; set; }
        public DateTime? FechaHoraDevolucionReal { get; set; }
        public string Estado { get; set; } = string.Empty;
    }

    private sealed class TopPersonaReporteItem
    {
        public int IdPersona { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public int Prestamos { get; set; }
        public int Reservas { get; set; }
        public int Total { get; set; }
    }

    private sealed class InventarioLlaveItem
    {
        public int IdLlave { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Ambiente { get; set; } = "-";
        public bool EsMaestra { get; set; }
        public string Estado { get; set; } = string.Empty;
        public int TotalPrestamos { get; set; }
        public DateTime? UltimoUso { get; set; }
    }

    private sealed class PrestamoVencidoItem
    {
        public int IdPrestamo { get; set; }
        public string Persona { get; set; } = string.Empty;
        public string Ci { get; set; } = string.Empty;
        public string Celular { get; set; } = "-";
        public string Llave { get; set; } = string.Empty;
        public string Ambiente { get; set; } = "-";
        public DateTime FechaHoraPrestamo { get; set; }
        public DateTime FechaEsperada { get; set; }
        public int DiasVencido { get; set; }
    }

    private sealed class ActividadAmbienteItem
    {
        public int IdAmbiente { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Ambiente { get; set; } = string.Empty;
        public int TotalPrestamos { get; set; }
        public int TotalReservas { get; set; }
        public int TotalActividad { get; set; }
        public double PromedioHorasPrestamo { get; set; }
    }

    private sealed class CumplimientoDevolucionItem
    {
        public int IdPrestamo { get; set; }
        public string Persona { get; set; } = string.Empty;
        public string Llave { get; set; } = string.Empty;
        public string Ambiente { get; set; } = "-";
        public string Estado { get; set; } = string.Empty;
        public DateTime FechaPrestamo { get; set; }
        public DateTime? FechaEsperada { get; set; }
        public DateTime? FechaReal { get; set; }
        public bool Evaluado { get; set; }
        public bool Cumple { get; set; }
        public bool VencidoSinDevolver { get; set; }
        public double HorasRetraso { get; set; }
        public string EtiquetaCumplimiento { get; set; } = string.Empty;
    }

    private sealed class OcupacionTurnoItem
    {
        public DateOnly Fecha { get; set; }
        public int IdTurno { get; set; }
        public string Turno { get; set; } = string.Empty;
        public int OrdenTurno { get; set; }
        public int TotalReservas { get; set; }
        public int TotalAmbientes { get; set; }
    }

    private sealed class DesempenoOperadorItem
    {
        public int IdUsuario { get; set; }
        public string Operador { get; set; } = string.Empty;
        public string Rol { get; set; } = "-";
        public int TotalPrestamos { get; set; }
        public int PrestamosPuntuales { get; set; }
        public int PrestamosTardios { get; set; }
        public int TotalReservas { get; set; }
        public int ReservasConfirmadas { get; set; }
        public int ReservasCanceladas { get; set; }
        public int TotalActividad { get; set; }
        public double CumplimientoPrestamosPct { get; set; }
        public double TasaConfirmacionReservasPct { get; set; }
        public double IndiceDesempeno { get; set; }
    }

    private sealed class RiesgoLlaveItem
    {
        public int IdLlave { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Ambiente { get; set; } = "-";
        public string Estado { get; set; } = string.Empty;
        public int TotalPrestamos { get; set; }
        public int PrestamosVencidos { get; set; }
        public int PrestamosActivos { get; set; }
        public int AlertasPendientes { get; set; }
        public int AlertasPerdida { get; set; }
        public int ReservasActivas { get; set; }
        public double PuntajeRiesgo { get; set; }
        public string NivelRiesgo { get; set; } = string.Empty;
    }

    private sealed class SeguridadTrazaIntentoItem
    {
        public DateTime FechaHora { get; set; }
        public string NombreUsuario { get; set; } = string.Empty;
        public string Ip { get; set; } = "-";
        public bool Exitoso { get; set; }
    }

    private sealed class SeguridadTrazaAuditoriaItem
    {
        public int IdAuditoria { get; set; }
        public DateTime FechaHora { get; set; }
        public string TablaAfectada { get; set; } = string.Empty;
        public string Operacion { get; set; } = string.Empty;
        public string Usuario { get; set; } = "Sistema";
        public string Resumen { get; set; } = "-";
    }

    public ReportesController(ApplicationDbContext context, IConfiguration configuration, IWebHostEnvironment hostingEnvironment)
    {
        _context = context;
        _nombreSistema = configuration["App:NombreSistema"] ?? "Sistema de Gestion de Llaves";
        _logoPdf = CargarLogoPdf(hostingEnvironment.ContentRootPath);
    }

    public IActionResult Index()
    {
        return View();
    }

    public async Task<IActionResult> Reservas()
    {
        await CargarFiltrosAsync();
        return View();
    }

    public async Task<IActionResult> Prestamos()
    {
        await CargarFiltrosAsync();
        return View();
    }

    public IActionResult TopPersonas()
    {
        return View();
    }

    public async Task<IActionResult> InventarioLlaves()
    {
        await CargarFiltrosAsync();
        return View();
    }

    public async Task<IActionResult> PrestamosVencidos()
    {
        await CargarFiltrosAsync();
        return View();
    }

    public IActionResult ActividadAmbiente()
    {
        return View();
    }

    public async Task<IActionResult> CumplimientoDevoluciones()
    {
        await CargarFiltrosAsync();
        return View();
    }

    public async Task<IActionResult> OcupacionTurnos()
    {
        await CargarFiltrosAsync();
        return View();
    }

    public IActionResult DesempenoOperadores()
    {
        return View();
    }

    public async Task<IActionResult> RiesgoLlaves()
    {
        await CargarFiltrosAsync();
        return View();
    }

    public IActionResult SeguridadTrazabilidad()
    {
        return View();
    }

    private async Task CargarFiltrosAsync()
    {
        ViewData["Ambientes"] = new SelectList(
            await _context.Ambientes
                .Where(a => a.Estado == "A")
                .OrderBy(a => a.Nombre)
                .Select(a => new { a.IdAmbiente, Nombre = a.Codigo + " — " + a.Nombre })
                .ToListAsync(),
            "IdAmbiente", "Nombre");

        ViewData["Llaves"] = new SelectList(
            await _context.Llaves
                .Where(l => l.Estado != "I")
                .OrderBy(l => l.Codigo)
                .Select(l => new { l.IdLlave, Nombre = l.Codigo })
                .ToListAsync(),
            "IdLlave", "Nombre");

        ViewData["Turnos"] = new SelectList(
            await _context.Turnos
                .Where(t => t.Estado == "A")
                .OrderBy(t => t.Orden)
                .ThenBy(t => t.Nombre)
                .Select(t => new { t.IdTurno, t.Nombre })
                .ToListAsync(),
            "IdTurno", "Nombre");
    }

    [HttpGet]
    public async Task<IActionResult> ReservasData(DateTime? fechaDesde, DateTime? fechaHasta, int? idAmbiente, int? idTurno, string? estado)
    {
        var data = await ObtenerReservasAsync(fechaDesde, fechaHasta, idAmbiente, idTurno, estado);

        return Ok(new
        {
            total = data.Count,
            data
        });
    }

    [HttpGet]
    public async Task<IActionResult> PrestamosData(DateTime? fechaDesde, DateTime? fechaHasta, int? idAmbiente, string? estado)
    {
        var data = await ObtenerPrestamosAsync(fechaDesde, fechaHasta, idAmbiente, estado);

        return Ok(new
        {
            total = data.Count,
            activos = data.Count(x => x.Estado == "A"),
            devueltos = data.Count(x => x.Estado == "D"),
            vencidos = data.Count(x => x.Estado == "V"),
            cancelados = data.Count(x => x.Estado == "C"),
            data
        });
    }

    [HttpGet]
    public async Task<IActionResult> TopPersonasData(DateTime? fechaDesde, DateTime? fechaHasta, int top = 10)
    {
        var ranking = await ObtenerTopPersonasAsync(fechaDesde, fechaHasta, top);

        return Ok(new
        {
            totalSolicitudes = ranking.Sum(x => x.Total),
            data = ranking
        });
    }

    [HttpGet]
    public async Task<IActionResult> InventarioLlavesData(int? idAmbiente, string? estado)
    {
        var data = await ObtenerInventarioLlavesAsync(idAmbiente, estado);
        return Ok(new { total = data.Count, data });
    }

    [HttpGet]
    public async Task<IActionResult> PrestamosVencidosData(int? idAmbiente)
    {
        var data = await ObtenerPrestamosVencidosAsync(idAmbiente);
        return Ok(new { total = data.Count, data });
    }

    [HttpGet]
    public async Task<IActionResult> ActividadAmbienteData(DateTime? fechaDesde, DateTime? fechaHasta)
    {
        var data = await ObtenerActividadAmbienteAsync(fechaDesde, fechaHasta);
        return Ok(new { totalActividad = data.Sum(x => x.TotalActividad), data });
    }

    [HttpGet]
    public async Task<IActionResult> CumplimientoDevolucionesData(DateTime? fechaDesde, DateTime? fechaHasta, int? idAmbiente)
    {
        var data = await ObtenerCumplimientoDevolucionesAsync(fechaDesde, fechaHasta, idAmbiente);
        var evaluados = data.Where(x => x.Evaluado).ToList();
        var tardios = evaluados.Where(x => !x.Cumple).ToList();

        return Ok(new
        {
            total = data.Count,
            evaluados = evaluados.Count,
            aTiempo = evaluados.Count(x => x.Cumple),
            tarde = tardios.Count,
            vencidosSinDevolver = data.Count(x => x.VencidoSinDevolver),
            cumplimientoPct = evaluados.Count > 0 ? Math.Round(evaluados.Count(x => x.Cumple) * 100.0 / evaluados.Count, 1) : 0,
            retrasoPromedioHoras = tardios.Any() ? Math.Round(tardios.Average(x => x.HorasRetraso), 1) : 0,
            topIncumplidores = tardios
                .GroupBy(x => x.Persona)
                .Select(g => new { persona = g.Key, casos = g.Count() })
                .OrderByDescending(x => x.casos)
                .ThenBy(x => x.persona)
                .Take(5)
                .ToList(),
            data
        });
    }

    [HttpGet]
    public async Task<IActionResult> OcupacionTurnosData(DateOnly? fechaDesde, DateOnly? fechaHasta, int? idAmbiente)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var desde = fechaDesde ?? hoy.AddDays(-7);
        var hasta = fechaHasta ?? hoy.AddDays(7);

        if (hasta < desde)
            (desde, hasta) = (hasta, desde);

        var data = await ObtenerOcupacionTurnosAsync(desde, hasta, idAmbiente);
        var turnos = await _context.Turnos
            .AsNoTracking()
            .Where(t => t.Estado == "A")
            .OrderBy(t => t.Orden)
            .ThenBy(t => t.Nombre)
            .Select(t => new { t.IdTurno, t.Nombre, t.Orden })
            .ToListAsync();

        var fechas = new List<DateOnly>();
        for (var fecha = desde; fecha <= hasta; fecha = fecha.AddDays(1))
            fechas.Add(fecha);

        var mapa = data.ToDictionary(
            x => (x.Fecha, x.IdTurno),
            x => (x.TotalReservas, x.TotalAmbientes));

        var series = turnos.Select(turno => new
        {
            name = turno.Nombre,
            data = fechas.Select(fecha => new
            {
                x = fecha.ToString("dd/MM"),
                y = mapa.TryGetValue((fecha, turno.IdTurno), out var valor) ? valor.TotalReservas : 0
            }).ToList()
        }).ToList();

        var detalle = data
            .OrderBy(x => x.Fecha)
            .ThenBy(x => x.OrdenTurno)
            .Select(x => new
            {
                fecha = x.Fecha.ToString("dd/MM/yyyy"),
                turno = x.Turno,
                reservas = x.TotalReservas,
                ambientes = x.TotalAmbientes
            })
            .ToList();

        var diaPico = data
            .GroupBy(x => x.Fecha)
            .Select(g => new { Fecha = g.Key, Total = g.Sum(x => x.TotalReservas) })
            .OrderByDescending(x => x.Total)
            .ThenBy(x => x.Fecha)
            .FirstOrDefault();

        var turnoPico = data
            .GroupBy(x => x.Turno)
            .Select(g => new { Turno = g.Key, Total = g.Sum(x => x.TotalReservas) })
            .OrderByDescending(x => x.Total)
            .ThenBy(x => x.Turno)
            .FirstOrDefault();

        return Ok(new
        {
            desde = desde.ToString("yyyy-MM-dd"),
            hasta = hasta.ToString("yyyy-MM-dd"),
            totalBloques = data.Sum(x => x.TotalReservas),
            maxValor = data.Any() ? data.Max(x => x.TotalReservas) : 0,
            diaPico = diaPico is null ? "-" : $"{diaPico.Fecha:dd/MM/yyyy} ({diaPico.Total})",
            turnoPico = turnoPico is null ? "-" : $"{turnoPico.Turno} ({turnoPico.Total})",
            series,
            detalle
        });
    }

    [HttpGet]
    public async Task<IActionResult> DesempenoOperadoresData(DateTime? fechaDesde, DateTime? fechaHasta)
    {
        var data = await ObtenerDesempenoOperadoresAsync(fechaDesde, fechaHasta);
        var mejor = data.FirstOrDefault();

        return Ok(new
        {
            totalOperadores = data.Count,
            actividadTotal = data.Sum(x => x.TotalActividad),
            cumplimientoPromedio = data.Any() ? Math.Round(data.Average(x => x.CumplimientoPrestamosPct), 1) : 0,
            mejorOperador = mejor?.Operador ?? "-",
            mejorIndice = mejor?.IndiceDesempeno ?? 0,
            data
        });
    }

    [HttpGet]
    public async Task<IActionResult> RiesgoLlavesData(int? idAmbiente, int top = 20)
    {
        var limite = Math.Clamp(top, 5, 100);
        var data = await ObtenerRiesgoLlavesAsync(idAmbiente, limite);

        return Ok(new
        {
            total = data.Count,
            criticas = data.Count(x => x.NivelRiesgo == "Alto"),
            riesgoPromedio = data.Any() ? Math.Round(data.Average(x => x.PuntajeRiesgo), 1) : 0,
            mayorRiesgo = data.FirstOrDefault()?.Codigo ?? "-",
            data
        });
    }

    [HttpGet]
    public async Task<IActionResult> SeguridadTrazabilidadData(DateTime? fechaDesde, DateTime? fechaHasta, int take = 120)
    {
        var limite = Math.Clamp(take, 20, 400);
        var (intentos, auditorias) = await ObtenerSeguridadTrazabilidadAsync(fechaDesde, fechaHasta, limite);

        var totalIntentos = intentos.Count;
        var fallidos = intentos.Count(x => !x.Exitoso);
        var exitosos = totalIntentos - fallidos;

        var intentosPorDia = intentos
            .GroupBy(x => x.FechaHora.Date)
            .OrderBy(g => g.Key)
            .Select(g => new
            {
                fecha = g.Key.ToString("dd/MM"),
                exitosos = g.Count(x => x.Exitoso),
                fallidos = g.Count(x => !x.Exitoso)
            })
            .ToList();

        var operacionesPorTipo = auditorias
            .GroupBy(x => x.Operacion)
            .Select(g => new { operacion = g.Key, total = g.Count() })
            .OrderByDescending(x => x.total)
            .ThenBy(x => x.operacion)
            .ToList();

        var topIpsFallidas = intentos
            .Where(x => !x.Exitoso && !string.IsNullOrWhiteSpace(x.Ip) && x.Ip != "-")
            .GroupBy(x => x.Ip)
            .Select(g => new { ip = g.Key, fallos = g.Count() })
            .OrderByDescending(x => x.fallos)
            .ThenBy(x => x.ip)
            .Take(5)
            .ToList();

        return Ok(new
        {
            totalIntentos,
            exitosos,
            fallidos,
            tasaFallos = totalIntentos > 0 ? Math.Round(fallidos * 100.0 / totalIntentos, 1) : 0,
            totalOperaciones = auditorias.Count,
            usuariosAuditados = auditorias
                .Where(x => !string.Equals(x.Usuario, "Sistema", StringComparison.OrdinalIgnoreCase))
                .Select(x => x.Usuario)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count(),
            intentosPorDia,
            operacionesPorTipo,
            topIpsFallidas,
            intentos,
            auditorias
        });
    }

    [HttpGet]
    public async Task<IActionResult> ExportarReservasPdf(DateTime? fechaDesde, DateTime? fechaHasta, int? idAmbiente, int? idTurno, string? estado)
    {
        var data = await ObtenerReservasAsync(fechaDesde, fechaHasta, idAmbiente, idTurno, estado);
        var fechaGeneracion = DateTime.Now;
        var usuarioReporte = ObtenerNombreUsuarioReporte();

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Reporte de Reservas", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(TablaCorporativa).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(2.2f);
                        columns.RelativeColumn(1.2f);
                        columns.RelativeColumn(1.8f);
                        columns.RelativeColumn(1.6f);
                        columns.RelativeColumn(1.6f);
                        columns.RelativeColumn(1.1f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("Persona");
                        header.Cell().Element(CellHeader).Text("Llave");
                        header.Cell().Element(CellHeader).Text("Ambiente");
                        header.Cell().Element(CellHeader).Text("Inicio");
                        header.Cell().Element(CellHeader).Text("Fin");
                        header.Cell().Element(CellHeader).Text("Estado");
                    });

                    foreach (var item in data)
                    {
                        table.Cell().Element(CellBody).Text(item.Persona);
                        table.Cell().Element(CellBody).Text(item.Llave);
                        table.Cell().Element(CellBody).Text(item.Ambiente);
                        table.Cell().Element(CellBody).Text(item.FechaInicio.ToLocalTime().ToString("dd/MM/yyyy HH:mm"));
                        table.Cell().Element(CellBody).Text(item.FechaFin.ToLocalTime().ToString("dd/MM/yyyy HH:mm"));
                        table.Cell().Element(CellBody).Text(TraducirEstadoReserva(item.Estado));
                    }

                    if (!data.Any())
                    {
                        table.Cell().ColumnSpan(6).Element(CellBody).AlignCenter().Text("Sin datos para el filtro seleccionado.");
                    }
                });

                page.Footer().Element(c => ConstruirPieCorporativo(c, $"Total: {data.Count} reserva(s)"));
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"reporte_reservas_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> ExportarPrestamosPdf(DateTime? fechaDesde, DateTime? fechaHasta, int? idAmbiente, string? estado)
    {
        var data = await ObtenerPrestamosAsync(fechaDesde, fechaHasta, idAmbiente, estado);
        var fechaGeneracion = DateTime.Now;
        var usuarioReporte = ObtenerNombreUsuarioReporte();

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Reporte de Préstamos", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(TablaCorporativa).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(0.9f);
                        columns.RelativeColumn(2.2f);
                        columns.RelativeColumn(1.2f);
                        columns.RelativeColumn(1.8f);
                        columns.RelativeColumn(1.7f);
                        columns.RelativeColumn(1.7f);
                        columns.RelativeColumn(1.1f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("#");
                        header.Cell().Element(CellHeader).Text("Persona");
                        header.Cell().Element(CellHeader).Text("Llave");
                        header.Cell().Element(CellHeader).Text("Ambiente");
                        header.Cell().Element(CellHeader).Text("Préstamo");
                        header.Cell().Element(CellHeader).Text("Devolución");
                        header.Cell().Element(CellHeader).Text("Estado");
                    });

                    foreach (var item in data)
                    {
                        table.Cell().Element(CellBody).Text($"#{item.IdPrestamo}");
                        table.Cell().Element(CellBody).Text(item.Persona);
                        table.Cell().Element(CellBody).Text(item.Llave);
                        table.Cell().Element(CellBody).Text(item.Ambiente);
                        table.Cell().Element(CellBody).Text(item.FechaHoraPrestamo.ToLocalTime().ToString("dd/MM/yyyy HH:mm"));
                        table.Cell().Element(CellBody).Text(item.FechaHoraDevolucionReal.HasValue ? item.FechaHoraDevolucionReal.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm") : "-");
                        table.Cell().Element(CellBody).Text(TraducirEstadoPrestamo(item.Estado));
                    }

                    if (!data.Any())
                    {
                        table.Cell().ColumnSpan(7).Element(CellBody).AlignCenter().Text("Sin datos para el filtro seleccionado.");
                    }
                });

                page.Footer().Element(c => ConstruirPieCorporativo(c, $"Total: {data.Count} préstamo(s)"));
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"reporte_prestamos_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> ExportarTopPersonasPdf(DateTime? fechaDesde, DateTime? fechaHasta, int top = 10)
    {
        var data = await ObtenerTopPersonasAsync(fechaDesde, fechaHasta, top);
        var fechaGeneracion = DateTime.Now;
        var usuarioReporte = ObtenerNombreUsuarioReporte();

        var pdf = Document.Create(container =>
        {
            // Sección 1: tabla (puede ocupar varias páginas según el tamaño de datos).
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Top Personas Solicitantes", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(TablaCorporativa).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(0.8f);
                        columns.RelativeColumn(2.8f);
                        columns.RelativeColumn(1.2f);
                        columns.RelativeColumn(1.2f);
                        columns.RelativeColumn(1.2f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("#");
                        header.Cell().Element(CellHeader).Text("Persona");
                        header.Cell().Element(CellHeader).Text("Préstamos");
                        header.Cell().Element(CellHeader).Text("Reservas");
                        header.Cell().Element(CellHeader).Text("Total");
                    });

                    for (var i = 0; i < data.Count; i++)
                    {
                        var item = data[i];
                        table.Cell().Element(CellBody).Text((i + 1).ToString());
                        table.Cell().Element(CellBody).Text(item.Nombre);
                        table.Cell().Element(CellBody).Text(item.Prestamos.ToString());
                        table.Cell().Element(CellBody).Text(item.Reservas.ToString());
                        table.Cell().Element(CellBody).Text(item.Total.ToString());
                    }

                    if (!data.Any())
                    {
                        table.Cell().ColumnSpan(5).Element(CellBody).AlignCenter().Text("Sin datos para el filtro seleccionado.");
                    }
                });

                page.Footer().Element(c => ConstruirPieCorporativo(c, $"Total solicitudes: {data.Sum(x => x.Total)}"));
            });

            // Sección 2: última página dedicada solo al gráfico.
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Top Personas Solicitantes - Gráfico", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(c => ConstruirGraficoTopPersonas(c, data));

                page.Footer().Element(c => ConstruirPieCorporativo(c, "Gráfico comparativo de solicitudes por persona"));
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"reporte_top_personas_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> ExportarInventarioLlavesPdf(int? idAmbiente, string? estado)
    {
        var data = await ObtenerInventarioLlavesAsync(idAmbiente, estado);
        var fechaGeneracion = DateTime.Now;
        var usuarioReporte = ObtenerNombreUsuarioReporte();

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Inventario de Llaves", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(TablaCorporativa).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(1f);
                        columns.RelativeColumn(2f);
                        columns.RelativeColumn(0.9f);
                        columns.RelativeColumn(1.2f);
                        columns.RelativeColumn(1f);
                        columns.RelativeColumn(1.7f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("Código");
                        header.Cell().Element(CellHeader).Text("Ambiente");
                        header.Cell().Element(CellHeader).Text("Maestra");
                        header.Cell().Element(CellHeader).Text("Estado");
                        header.Cell().Element(CellHeader).Text("Préstamos");
                        header.Cell().Element(CellHeader).Text("Último Uso");
                    });

                    foreach (var item in data)
                    {
                        table.Cell().Element(CellBody).Text(item.Codigo);
                        table.Cell().Element(CellBody).Text(item.Ambiente);
                        table.Cell().Element(CellBody).Text(item.EsMaestra ? "Sí" : "No");
                        table.Cell().Element(CellBody).Text(TraducirEstadoLlave(item.Estado));
                        table.Cell().Element(CellBody).Text(item.TotalPrestamos.ToString());
                        table.Cell().Element(CellBody).Text(item.UltimoUso.HasValue ? item.UltimoUso.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm") : "-");
                    }

                    if (!data.Any())
                        table.Cell().ColumnSpan(6).Element(CellBody).AlignCenter().Text("Sin datos para el filtro seleccionado.");
                });

                page.Footer().Element(c => ConstruirPieCorporativo(c, $"Total: {data.Count} llave(s)"));
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"reporte_inventario_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> ExportarPrestamosVencidosPdf(int? idAmbiente)
    {
        var data = await ObtenerPrestamosVencidosAsync(idAmbiente);
        var fechaGeneracion = DateTime.Now;
        var usuarioReporte = ObtenerNombreUsuarioReporte();

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Préstamos Vencidos / No Devueltos", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(TablaCorporativa).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(0.8f);
                        columns.RelativeColumn(2f);
                        columns.RelativeColumn(1.2f);
                        columns.RelativeColumn(1.2f);
                        columns.RelativeColumn(1f);
                        columns.RelativeColumn(1.8f);
                        columns.RelativeColumn(1.2f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("#");
                        header.Cell().Element(CellHeader).Text("Persona");
                        header.Cell().Element(CellHeader).Text("CI");
                        header.Cell().Element(CellHeader).Text("Celular");
                        header.Cell().Element(CellHeader).Text("Llave");
                        header.Cell().Element(CellHeader).Text("Vto. Esperado");
                        header.Cell().Element(CellHeader).Text("Días vencido");
                    });

                    foreach (var item in data)
                    {
                        table.Cell().Element(CellBody).Text($"#{item.IdPrestamo}");
                        table.Cell().Element(CellBody).Text(item.Persona);
                        table.Cell().Element(CellBody).Text(item.Ci);
                        table.Cell().Element(CellBody).Text(item.Celular);
                        table.Cell().Element(CellBody).Text(item.Llave);
                        table.Cell().Element(CellBody).Text(item.FechaEsperada.ToLocalTime().ToString("dd/MM/yyyy HH:mm"));
                        table.Cell().Element(CellBody).Text(item.DiasVencido == 0 ? "< 1 día" : $"{item.DiasVencido} día(s)");
                    }

                    if (!data.Any())
                        table.Cell().ColumnSpan(7).Element(CellBody).AlignCenter().Text("Sin préstamos vencidos.");
                });

                page.Footer().Element(c => ConstruirPieCorporativo(c, $"Total: {data.Count} préstamo(s) vencido(s)"));
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"reporte_vencidos_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> ExportarActividadAmbientePdf(DateTime? fechaDesde, DateTime? fechaHasta)
    {
        var data = await ObtenerActividadAmbienteAsync(fechaDesde, fechaHasta);
        var fechaGeneracion = DateTime.Now;
        var usuarioReporte = ObtenerNombreUsuarioReporte();

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Actividad por Ambiente", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(TablaCorporativa).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(1.2f);
                        columns.RelativeColumn(2.5f);
                        columns.RelativeColumn(1.3f);
                        columns.RelativeColumn(1.3f);
                        columns.RelativeColumn(1.3f);
                        columns.RelativeColumn(2f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("Código");
                        header.Cell().Element(CellHeader).Text("Ambiente");
                        header.Cell().Element(CellHeader).Text("Préstamos");
                        header.Cell().Element(CellHeader).Text("Reservas");
                        header.Cell().Element(CellHeader).Text("Total");
                        header.Cell().Element(CellHeader).Text("Prom. Horas Préstamo");
                    });

                    foreach (var item in data)
                    {
                        table.Cell().Element(CellBody).Text(item.Codigo);
                        table.Cell().Element(CellBody).Text(item.Ambiente);
                        table.Cell().Element(CellBody).Text(item.TotalPrestamos.ToString());
                        table.Cell().Element(CellBody).Text(item.TotalReservas.ToString());
                        table.Cell().Element(CellBody).Text(item.TotalActividad.ToString());
                        table.Cell().Element(CellBody).Text(item.PromedioHorasPrestamo > 0 ? $"{item.PromedioHorasPrestamo} h" : "—");
                    }

                    if (!data.Any())
                        table.Cell().ColumnSpan(6).Element(CellBody).AlignCenter().Text("Sin actividad para el periodo seleccionado.");
                });

                page.Footer().Element(c =>
                    ConstruirPieCorporativo(c, $"Total actividad: {data.Sum(x => x.TotalActividad)} | Ambientes: {data.Count}"));
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"reporte_actividad_ambiente_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> ExportarCumplimientoDevolucionesPdf(DateTime? fechaDesde, DateTime? fechaHasta, int? idAmbiente)
    {
        var data = await ObtenerCumplimientoDevolucionesAsync(fechaDesde, fechaHasta, idAmbiente);
        var evaluados = data.Where(x => x.Evaluado).ToList();
        var aTiempo = evaluados.Count(x => x.Cumple);
        var tarde = evaluados.Count(x => !x.Cumple);
        var vencidosSinDevolver = data.Count(x => x.VencidoSinDevolver);
        var fechaGeneracion = DateTime.Now;
        var usuarioReporte = ObtenerNombreUsuarioReporte();

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Cumplimiento de Devoluciones (SLA)", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(TablaCorporativa).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(2.2f);
                        columns.RelativeColumn(1f);
                        columns.RelativeColumn(1.5f);
                        columns.RelativeColumn(1.5f);
                        columns.RelativeColumn(1f);
                        columns.RelativeColumn(1.4f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("Persona");
                        header.Cell().Element(CellHeader).Text("Llave");
                        header.Cell().Element(CellHeader).Text("Esperada");
                        header.Cell().Element(CellHeader).Text("Real");
                        header.Cell().Element(CellHeader).Text("Retraso");
                        header.Cell().Element(CellHeader).Text("Resultado");
                    });

                    foreach (var item in data)
                    {
                        var fechaReal = item.FechaReal.HasValue
                            ? item.FechaReal.Value.ToLocalTime().ToString("dd/MM HH:mm")
                            : item.VencidoSinDevolver ? "Pendiente (vencido)" : "Pendiente";

                        var retraso = item.Evaluado
                            ? (item.HorasRetraso > 0 ? $"{Math.Round(item.HorasRetraso, 1)} h" : "0 h")
                            : "—";

                        table.Cell().Element(CellBody).Text(item.Persona);
                        table.Cell().Element(CellBody).Text(item.Llave);
                        table.Cell().Element(CellBody).Text(item.FechaEsperada.HasValue ? item.FechaEsperada.Value.ToLocalTime().ToString("dd/MM HH:mm") : "Sin estimación");
                        table.Cell().Element(CellBody).Text(fechaReal);
                        table.Cell().Element(CellBody).Text(retraso);
                        table.Cell().Element(CellBody).Text(item.EtiquetaCumplimiento);
                    }

                    if (!data.Any())
                        table.Cell().ColumnSpan(6).Element(CellBody).AlignCenter().Text("Sin datos para el filtro seleccionado.");
                });

                var pct = evaluados.Count > 0 ? Math.Round(aTiempo * 100.0 / evaluados.Count, 1) : 0;
                page.Footer().Element(c => ConstruirPieCorporativo(c,
                    $"Evaluados: {evaluados.Count} | A tiempo: {aTiempo} | Tarde: {evaluados.Count - aTiempo} | Cumplimiento: {pct}%"));
            });

            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Cumplimiento de Devoluciones (SLA) - Gráfico", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12)
                    .Element(c => ConstruirGraficoCumplimientoSla(c, aTiempo, tarde, vencidosSinDevolver));

                page.Footer().Element(c => ConstruirPieCorporativo(c, "Visualización comparativa de cumplimiento"));
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"reporte_cumplimiento_devoluciones_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> ExportarOcupacionTurnosPdf(DateOnly? fechaDesde, DateOnly? fechaHasta, int? idAmbiente)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var desde = fechaDesde ?? hoy.AddDays(-7);
        var hasta = fechaHasta ?? hoy.AddDays(7);

        if (hasta < desde)
            (desde, hasta) = (hasta, desde);

        var data = await ObtenerOcupacionTurnosAsync(desde, hasta, idAmbiente);
        var fechaGeneracion = DateTime.Now;
        var usuarioReporte = ObtenerNombreUsuarioReporte();

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Ocupación por Turnos", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(TablaCorporativa).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(1.2f);
                        columns.RelativeColumn(2f);
                        columns.RelativeColumn(1f);
                        columns.RelativeColumn(1.4f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("Fecha");
                        header.Cell().Element(CellHeader).Text("Turno");
                        header.Cell().Element(CellHeader).Text("Reservas");
                        header.Cell().Element(CellHeader).Text("Ambientes");
                    });

                    foreach (var item in data.OrderBy(x => x.Fecha).ThenBy(x => x.OrdenTurno))
                    {
                        table.Cell().Element(CellBody).Text(item.Fecha.ToString("dd/MM/yyyy"));
                        table.Cell().Element(CellBody).Text(item.Turno);
                        table.Cell().Element(CellBody).Text(item.TotalReservas.ToString());
                        table.Cell().Element(CellBody).Text(item.TotalAmbientes.ToString());
                    }

                    if (!data.Any())
                        table.Cell().ColumnSpan(4).Element(CellBody).AlignCenter().Text("Sin ocupación para el periodo seleccionado.");
                });

                page.Footer().Element(c => ConstruirPieCorporativo(c,
                    $"Periodo: {desde:dd/MM/yyyy} - {hasta:dd/MM/yyyy} | Bloques reservados: {data.Sum(x => x.TotalReservas)}"));
            });

            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Ocupación por Turnos - Gráfico", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12)
                    .Element(c => ConstruirGraficoOcupacionTurnos(c, data));

                page.Footer().Element(c => ConstruirPieCorporativo(c, "Visualización de demanda por turno"));
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"reporte_ocupacion_turnos_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> ExportarDesempenoOperadoresPdf(DateTime? fechaDesde, DateTime? fechaHasta)
    {
        var data = await ObtenerDesempenoOperadoresAsync(fechaDesde, fechaHasta);
        var fechaGeneracion = DateTime.Now;
        var usuarioReporte = ObtenerNombreUsuarioReporte();

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Desempeño por Operador", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(TablaCorporativa).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(2.4f);
                        columns.RelativeColumn(1.3f);
                        columns.RelativeColumn(1f);
                        columns.RelativeColumn(1f);
                        columns.RelativeColumn(1.3f);
                        columns.RelativeColumn(1.5f);
                        columns.RelativeColumn(1f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("Operador");
                        header.Cell().Element(CellHeader).Text("Rol");
                        header.Cell().Element(CellHeader).Text("Prést.");
                        header.Cell().Element(CellHeader).Text("Reserv.");
                        header.Cell().Element(CellHeader).Text("Cumplimiento");
                        header.Cell().Element(CellHeader).Text("Confirmación");
                        header.Cell().Element(CellHeader).Text("Índice");
                    });

                    foreach (var item in data)
                    {
                        table.Cell().Element(CellBody).Text(item.Operador);
                        table.Cell().Element(CellBody).Text(item.Rol);
                        table.Cell().Element(CellBody).Text(item.TotalPrestamos.ToString());
                        table.Cell().Element(CellBody).Text(item.TotalReservas.ToString());
                        table.Cell().Element(CellBody).Text($"{item.CumplimientoPrestamosPct}%");
                        table.Cell().Element(CellBody).Text($"{item.TasaConfirmacionReservasPct}%");
                        table.Cell().Element(CellBody).Text(item.IndiceDesempeno.ToString("0.0"));
                    }

                    if (!data.Any())
                        table.Cell().ColumnSpan(7).Element(CellBody).AlignCenter().Text("Sin actividad de operadores para el periodo seleccionado.");
                });

                page.Footer().Element(c => ConstruirPieCorporativo(c,
                    $"Operadores con actividad: {data.Count} | Actividad total: {data.Sum(x => x.TotalActividad)}"));
            });

            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Desempeño por Operador - Gráfico", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12)
                    .Element(c => ConstruirGraficoDesempenoOperadores(c, data));

                page.Footer().Element(c => ConstruirPieCorporativo(c, "Comparativo de índice de desempeño"));
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"reporte_desempeno_operadores_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> ExportarRiesgoLlavesPdf(int? idAmbiente, int top = 20)
    {
        var limite = Math.Clamp(top, 5, 100);
        var data = await ObtenerRiesgoLlavesAsync(idAmbiente, limite);
        var fechaGeneracion = DateTime.Now;
        var usuarioReporte = ObtenerNombreUsuarioReporte();

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Riesgo por Llave", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(TablaCorporativa).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(1f);
                        columns.RelativeColumn(2f);
                        columns.RelativeColumn(1.1f);
                        columns.RelativeColumn(1f);
                        columns.RelativeColumn(1f);
                        columns.RelativeColumn(1f);
                        columns.RelativeColumn(1.2f);
                        columns.RelativeColumn(1f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("Llave");
                        header.Cell().Element(CellHeader).Text("Ambiente");
                        header.Cell().Element(CellHeader).Text("Estado");
                        header.Cell().Element(CellHeader).Text("Prést.");
                        header.Cell().Element(CellHeader).Text("Venc.");
                        header.Cell().Element(CellHeader).Text("Alertas");
                        header.Cell().Element(CellHeader).Text("Nivel");
                        header.Cell().Element(CellHeader).Text("Puntaje");
                    });

                    foreach (var item in data)
                    {
                        table.Cell().Element(CellBody).Text(item.Codigo);
                        table.Cell().Element(CellBody).Text(item.Ambiente);
                        table.Cell().Element(CellBody).Text(TraducirEstadoLlave(item.Estado));
                        table.Cell().Element(CellBody).Text(item.TotalPrestamos.ToString());
                        table.Cell().Element(CellBody).Text(item.PrestamosVencidos.ToString());
                        table.Cell().Element(CellBody).Text(item.AlertasPendientes.ToString());
                        table.Cell().Element(CellBody).Text(item.NivelRiesgo);
                        table.Cell().Element(CellBody).Text(item.PuntajeRiesgo.ToString("0.0"));
                    }

                    if (!data.Any())
                        table.Cell().ColumnSpan(8).Element(CellBody).AlignCenter().Text("Sin llaves para evaluar riesgo.");
                });

                page.Footer().Element(c => ConstruirPieCorporativo(c,
                    $"Llaves críticas: {data.Count(x => x.NivelRiesgo == "Alto")} | Riesgo promedio: {(data.Any() ? Math.Round(data.Average(x => x.PuntajeRiesgo), 1) : 0)}"));
            });

            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Riesgo por Llave - Gráfico", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12)
                    .Element(c => ConstruirGraficoRiesgoLlaves(c, data));

                page.Footer().Element(c => ConstruirPieCorporativo(c, "Visualización de llaves con mayor criticidad"));
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"reporte_riesgo_llaves_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> ExportarSeguridadTrazabilidadPdf(DateTime? fechaDesde, DateTime? fechaHasta, int take = 120)
    {
        var limite = Math.Clamp(take, 20, 400);
        var (intentos, auditorias) = await ObtenerSeguridadTrazabilidadAsync(fechaDesde, fechaHasta, limite);
        var fechaGeneracion = DateTime.Now;
        var usuarioReporte = ObtenerNombreUsuarioReporte();

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Seguridad y Trazabilidad - Accesos", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(TablaCorporativa).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(0.9f);
                        columns.RelativeColumn(1.6f);
                        columns.RelativeColumn(2f);
                        columns.RelativeColumn(1.8f);
                        columns.RelativeColumn(1.2f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("#");
                        header.Cell().Element(CellHeader).Text("Fecha");
                        header.Cell().Element(CellHeader).Text("Usuario");
                        header.Cell().Element(CellHeader).Text("IP");
                        header.Cell().Element(CellHeader).Text("Resultado");
                    });

                    for (var i = 0; i < intentos.Count; i++)
                    {
                        var item = intentos[i];
                        table.Cell().Element(CellBody).Text((i + 1).ToString());
                        table.Cell().Element(CellBody).Text(item.FechaHora.ToLocalTime().ToString("dd/MM/yyyy HH:mm"));
                        table.Cell().Element(CellBody).Text(item.NombreUsuario);
                        table.Cell().Element(CellBody).Text(item.Ip);
                        table.Cell().Element(CellBody).Text(item.Exitoso ? "Exitoso" : "Fallido");
                    }

                    if (!intentos.Any())
                        table.Cell().ColumnSpan(5).Element(CellBody).AlignCenter().Text("Sin intentos de acceso para el periodo seleccionado.");
                });

                var totalIntentos = intentos.Count;
                var fallidos = intentos.Count(x => !x.Exitoso);
                page.Footer().Element(c => ConstruirPieCorporativo(c,
                    $"Intentos: {totalIntentos} | Fallidos: {fallidos} | Tasa fallo: {(totalIntentos > 0 ? Math.Round(fallidos * 100.0 / totalIntentos, 1) : 0)}%"));
            });

            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Seguridad y Trazabilidad - Auditoría", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12).Element(TablaCorporativa).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(0.8f);
                        columns.RelativeColumn(1.5f);
                        columns.RelativeColumn(1.3f);
                        columns.RelativeColumn(1.3f);
                        columns.RelativeColumn(1.6f);
                        columns.RelativeColumn(2.8f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("#");
                        header.Cell().Element(CellHeader).Text("Fecha");
                        header.Cell().Element(CellHeader).Text("Tabla");
                        header.Cell().Element(CellHeader).Text("Operación");
                        header.Cell().Element(CellHeader).Text("Usuario");
                        header.Cell().Element(CellHeader).Text("Resumen");
                    });

                    for (var i = 0; i < auditorias.Count; i++)
                    {
                        var item = auditorias[i];
                        table.Cell().Element(CellBody).Text((i + 1).ToString());
                        table.Cell().Element(CellBody).Text(item.FechaHora.ToLocalTime().ToString("dd/MM/yyyy HH:mm"));
                        table.Cell().Element(CellBody).Text(item.TablaAfectada);
                        table.Cell().Element(CellBody).Text(item.Operacion);
                        table.Cell().Element(CellBody).Text(item.Usuario);
                        table.Cell().Element(CellBody).Text(item.Resumen);
                    }

                    if (!auditorias.Any())
                        table.Cell().ColumnSpan(6).Element(CellBody).AlignCenter().Text("Sin eventos de auditoría para el periodo seleccionado.");
                });

                page.Footer().Element(c => ConstruirPieCorporativo(c, $"Eventos de auditoría: {auditorias.Count}"));
            });

            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ConstruirEncabezadoCorporativo(c, "Seguridad y Trazabilidad - Gráficos", usuarioReporte, fechaGeneracion));

                page.Content().PaddingTop(12)
                    .Element(c => ConstruirGraficoSeguridadTrazabilidad(c, intentos, auditorias));

                page.Footer().Element(c => ConstruirPieCorporativo(c, "Resumen visual de accesos y auditoría"));
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"reporte_seguridad_trazabilidad_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    private async Task<List<ReservaReporteItem>> ObtenerReservasAsync(DateTime? fechaDesde, DateTime? fechaHasta, int? idAmbiente, int? idTurno, string? estado)
    {
        var query = _context.Reservas
            .Include(r => r.Persona)
            .Include(r => r.Llave)
                .ThenInclude(l => l.Ambiente)
            .AsQueryable();

        if (fechaDesde.HasValue)
        {
            var desde = DateTime.SpecifyKind(fechaDesde.Value.Date, DateTimeKind.Utc);
            query = query.Where(r => r.FechaInicio >= desde);
        }

        if (fechaHasta.HasValue)
        {
            var hasta = DateTime.SpecifyKind(fechaHasta.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            query = query.Where(r => r.FechaInicio <= hasta);
        }

        if (idAmbiente.HasValue)
            query = query.Where(r => r.Llave.IdAmbiente == idAmbiente.Value);

        if (idTurno.HasValue)
            query = query.Where(r => r.ReservaTurnos.Any(rt => rt.IdTurno == idTurno.Value));

        if (!string.IsNullOrWhiteSpace(estado))
            query = query.Where(r => r.Estado == estado);

        return await query
            .OrderByDescending(r => r.FechaInicio)
            .Select(r => new ReservaReporteItem
            {
                IdReserva = r.IdReserva,
                Persona = r.Persona.Nombres + " " + r.Persona.Apellidos,
                FechaInicio = r.FechaInicio,
                FechaFin = r.FechaFin,
                Estado = r.Estado,
                Llave = r.Llave.Codigo,
                Ambiente = r.Llave.Ambiente != null ? r.Llave.Ambiente.Nombre : "-"
            })
            .ToListAsync();
    }

    private async Task<List<PrestamoReporteItem>> ObtenerPrestamosAsync(DateTime? fechaDesde, DateTime? fechaHasta, int? idAmbiente, string? estado)
    {
        var query = _context.Prestamos
            .Include(p => p.Persona)
            .Include(p => p.Llave)
                .ThenInclude(l => l.Ambiente)
            .AsQueryable();

        if (fechaDesde.HasValue)
        {
            var desde = DateTime.SpecifyKind(fechaDesde.Value.Date, DateTimeKind.Utc);
            query = query.Where(p => p.FechaHoraPrestamo >= desde);
        }

        if (fechaHasta.HasValue)
        {
            var hasta = DateTime.SpecifyKind(fechaHasta.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            query = query.Where(p => p.FechaHoraPrestamo <= hasta);
        }

        if (idAmbiente.HasValue)
            query = query.Where(p => p.Llave.IdAmbiente == idAmbiente.Value);

        if (!string.IsNullOrWhiteSpace(estado))
            query = query.Where(p => p.Estado == estado);

        return await query
            .OrderByDescending(p => p.FechaHoraPrestamo)
            .Select(p => new PrestamoReporteItem
            {
                IdPrestamo = p.IdPrestamo,
                Persona = p.Persona.Nombres + " " + p.Persona.Apellidos,
                FechaHoraPrestamo = p.FechaHoraPrestamo,
                FechaHoraDevolucionReal = p.FechaHoraDevolucionReal,
                Estado = p.Estado,
                Llave = p.Llave.Codigo,
                Ambiente = p.Llave.Ambiente != null ? p.Llave.Ambiente.Nombre : "-"
            })
            .ToListAsync();
    }

    private async Task<List<TopPersonaReporteItem>> ObtenerTopPersonasAsync(DateTime? fechaDesde, DateTime? fechaHasta, int top)
    {
        var prestamos = _context.Prestamos.AsQueryable();
        var reservas = _context.Reservas.AsQueryable();

        if (fechaDesde.HasValue)
        {
            var desde = DateTime.SpecifyKind(fechaDesde.Value.Date, DateTimeKind.Utc);
            prestamos = prestamos.Where(p => p.FechaHoraPrestamo >= desde);
            reservas = reservas.Where(r => r.FechaInicio >= desde);
        }

        if (fechaHasta.HasValue)
        {
            var hasta = DateTime.SpecifyKind(fechaHasta.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            prestamos = prestamos.Where(p => p.FechaHoraPrestamo <= hasta);
            reservas = reservas.Where(r => r.FechaInicio <= hasta);
        }

        var topPrestamos = await prestamos
            .GroupBy(p => p.IdPersona)
            .Select(g => new { IdPersona = g.Key, Cantidad = g.Count() })
            .ToListAsync();

        var topReservas = await reservas
            .GroupBy(r => r.IdPersona)
            .Select(g => new { IdPersona = g.Key, Cantidad = g.Count() })
            .ToListAsync();

        var personas = await _context.Personas
            .Select(p => new { p.IdPersona, Nombre = p.Nombres + " " + p.Apellidos })
            .ToDictionaryAsync(p => p.IdPersona, p => p.Nombre);

        return topPrestamos
            .Select(p => new TopPersonaReporteItem
            {
                IdPersona = p.IdPersona,
                Prestamos = p.Cantidad,
                Reservas = topReservas.FirstOrDefault(r => r.IdPersona == p.IdPersona)?.Cantidad ?? 0
            })
            .Concat(
                topReservas
                    .Where(r => !topPrestamos.Any(p => p.IdPersona == r.IdPersona))
                    .Select(r => new TopPersonaReporteItem
                    {
                        IdPersona = r.IdPersona,
                        Prestamos = 0,
                        Reservas = r.Cantidad
                    })
            )
            .Select(x => new TopPersonaReporteItem
            {
                IdPersona = x.IdPersona,
                Nombre = personas.ContainsKey(x.IdPersona) ? personas[x.IdPersona] : "Persona no encontrada",
                Prestamos = x.Prestamos,
                Reservas = x.Reservas,
                Total = x.Prestamos + x.Reservas
            })
            .OrderByDescending(x => x.Total)
            .ThenBy(x => x.Nombre)
            .Take(top)
            .ToList();
    }

    private async Task<List<InventarioLlaveItem>> ObtenerInventarioLlavesAsync(int? idAmbiente, string? estado)
    {
        var query = _context.Llaves
            .Include(l => l.Ambiente)
            .AsQueryable();

        if (idAmbiente.HasValue)
            query = query.Where(l => l.IdAmbiente == idAmbiente.Value);

        if (!string.IsNullOrWhiteSpace(estado))
            query = query.Where(l => l.Estado == estado);
        else
            query = query.Where(l => l.Estado != "I");

        var llaves = await query.OrderBy(l => l.Codigo).ToListAsync();
        var idLlaves = llaves.Select(l => l.IdLlave).ToList();

        var conteoPrestamos = await _context.Prestamos
            .Where(p => idLlaves.Contains(p.IdLlave))
            .GroupBy(p => p.IdLlave)
            .Select(g => new { IdLlave = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.IdLlave, x => x.Total);

        var ultimosPrestamos = await _context.Prestamos
            .Where(p => idLlaves.Contains(p.IdLlave))
            .OrderByDescending(p => p.FechaHoraPrestamo)
            .ToListAsync();

        var ultimosPorLlave = ultimosPrestamos
            .GroupBy(p => p.IdLlave)
            .ToDictionary(g => g.Key, g => g.First());

        return llaves.Select(l =>
        {
            ultimosPorLlave.TryGetValue(l.IdLlave, out var ultimo);
            return new InventarioLlaveItem
            {
                IdLlave = l.IdLlave,
                Codigo = l.Codigo,
                Ambiente = l.Ambiente?.Nombre ?? "-",
                EsMaestra = l.EsMaestra,
                Estado = l.Estado,
                TotalPrestamos = conteoPrestamos.GetValueOrDefault(l.IdLlave, 0),
                UltimoUso = ultimo?.FechaHoraPrestamo
            };
        }).ToList();
    }

    private async Task<List<PrestamoVencidoItem>> ObtenerPrestamosVencidosAsync(int? idAmbiente)
    {
        var ahora = DateTime.UtcNow;

        var query = _context.Prestamos
            .Include(p => p.Persona)
            .Include(p => p.Llave)
                .ThenInclude(l => l.Ambiente)
            .Where(p => p.Estado == "A"
                     && p.FechaHoraDevolucionEsperada.HasValue
                     && p.FechaHoraDevolucionEsperada.Value < ahora)
            .AsQueryable();

        if (idAmbiente.HasValue)
            query = query.Where(p => p.Llave.IdAmbiente == idAmbiente.Value);

        var prestamos = await query.OrderBy(p => p.FechaHoraDevolucionEsperada).ToListAsync();

        return prestamos.Select(p => new PrestamoVencidoItem
        {
            IdPrestamo = p.IdPrestamo,
            Persona = p.Persona.Nombres + " " + p.Persona.Apellidos,
            Ci = p.Persona.Ci,
            Celular = p.Persona.Celular ?? "-",
            Llave = p.Llave.Codigo,
            Ambiente = p.Llave.Ambiente?.Nombre ?? "-",
            FechaHoraPrestamo = p.FechaHoraPrestamo,
            FechaEsperada = p.FechaHoraDevolucionEsperada!.Value,
            DiasVencido = (int)(ahora - p.FechaHoraDevolucionEsperada!.Value).TotalDays
        }).ToList();
    }

    private async Task<List<ActividadAmbienteItem>> ObtenerActividadAmbienteAsync(DateTime? fechaDesde, DateTime? fechaHasta)
    {
        var prestamosQuery = _context.Prestamos.Include(p => p.Llave).AsQueryable();
        var reservasQuery = _context.Reservas.Include(r => r.Llave).AsQueryable();

        if (fechaDesde.HasValue)
        {
            var desde = DateTime.SpecifyKind(fechaDesde.Value.Date, DateTimeKind.Utc);
            prestamosQuery = prestamosQuery.Where(p => p.FechaHoraPrestamo >= desde);
            reservasQuery = reservasQuery.Where(r => r.FechaInicio >= desde);
        }

        if (fechaHasta.HasValue)
        {
            var hasta = DateTime.SpecifyKind(fechaHasta.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            prestamosQuery = prestamosQuery.Where(p => p.FechaHoraPrestamo <= hasta);
            reservasQuery = reservasQuery.Where(r => r.FechaInicio <= hasta);
        }

        var prestamos = await prestamosQuery.ToListAsync();
        var reservas = await reservasQuery.ToListAsync();

        var ambientes = await _context.Ambientes
            .Where(a => a.Estado == "A")
            .OrderBy(a => a.Nombre)
            .ToListAsync();

        return ambientes.Select(a =>
        {
            var pres = prestamos.Where(p => p.Llave.IdAmbiente == a.IdAmbiente).ToList();
            var res = reservas.Where(r => r.Llave.IdAmbiente == a.IdAmbiente).ToList();
            var conDev = pres.Where(p => p.FechaHoraDevolucionReal.HasValue).ToList();
            var horasTotal = conDev.Sum(p => (p.FechaHoraDevolucionReal!.Value - p.FechaHoraPrestamo).TotalHours);

            return new ActividadAmbienteItem
            {
                IdAmbiente = a.IdAmbiente,
                Codigo = a.Codigo,
                Ambiente = a.Nombre,
                TotalPrestamos = pres.Count,
                TotalReservas = res.Count,
                TotalActividad = pres.Count + res.Count,
                PromedioHorasPrestamo = conDev.Count > 0 ? Math.Round(horasTotal / conDev.Count, 1) : 0
            };
        })
        .Where(x => x.TotalActividad > 0)
        .OrderByDescending(x => x.TotalActividad)
        .ToList();
    }

    private async Task<List<CumplimientoDevolucionItem>> ObtenerCumplimientoDevolucionesAsync(DateTime? fechaDesde, DateTime? fechaHasta, int? idAmbiente)
    {
        var query = _context.Prestamos
            .Include(p => p.Persona)
            .Include(p => p.Llave)
                .ThenInclude(l => l.Ambiente)
            .AsQueryable();

        if (fechaDesde.HasValue)
        {
            var desde = DateTime.SpecifyKind(fechaDesde.Value.Date, DateTimeKind.Utc);
            query = query.Where(p => p.FechaHoraPrestamo >= desde);
        }

        if (fechaHasta.HasValue)
        {
            var hasta = DateTime.SpecifyKind(fechaHasta.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            query = query.Where(p => p.FechaHoraPrestamo <= hasta);
        }

        if (idAmbiente.HasValue)
            query = query.Where(p => p.Llave.IdAmbiente == idAmbiente.Value);

        var ahora = DateTime.UtcNow;
        var prestamos = await query
            .OrderByDescending(p => p.FechaHoraPrestamo)
            .ToListAsync();

        return prestamos.Select(p =>
        {
            var evaluado = p.FechaHoraDevolucionEsperada.HasValue;
            var referencia = p.FechaHoraDevolucionReal
                ?? ((p.Estado == "A" || p.Estado == "V") ? ahora : (DateTime?)null);

            var vencidoSinDevolver = false;
            var cumple = false;
            var horasRetraso = 0d;
            var etiqueta = "Sin estimación";

            if (evaluado && p.FechaHoraDevolucionEsperada.HasValue)
            {
                if (referencia.HasValue)
                {
                    var diferenciaHoras = (referencia.Value - p.FechaHoraDevolucionEsperada.Value).TotalHours;
                    horasRetraso = diferenciaHoras > 0 ? Math.Round(diferenciaHoras, 2) : 0;
                    cumple = diferenciaHoras <= 0;

                    if (p.FechaHoraDevolucionReal.HasValue)
                    {
                        etiqueta = cumple ? "A tiempo" : "Devuelto tarde";
                    }
                    else if (diferenciaHoras > 0)
                    {
                        etiqueta = "Vencido sin devolver";
                        vencidoSinDevolver = true;
                    }
                    else
                    {
                        etiqueta = "En plazo";
                        cumple = true;
                    }
                }
                else
                {
                    etiqueta = "Sin movimiento";
                    cumple = true;
                }
            }

            return new CumplimientoDevolucionItem
            {
                IdPrestamo = p.IdPrestamo,
                Persona = p.Persona.Nombres + " " + p.Persona.Apellidos,
                Llave = p.Llave.Codigo,
                Ambiente = p.Llave.Ambiente?.Nombre ?? "-",
                Estado = p.Estado,
                FechaPrestamo = p.FechaHoraPrestamo,
                FechaEsperada = p.FechaHoraDevolucionEsperada,
                FechaReal = p.FechaHoraDevolucionReal,
                Evaluado = evaluado,
                Cumple = cumple,
                VencidoSinDevolver = vencidoSinDevolver,
                HorasRetraso = horasRetraso,
                EtiquetaCumplimiento = etiqueta
            };
        }).ToList();
    }

    private async Task<List<OcupacionTurnoItem>> ObtenerOcupacionTurnosAsync(DateOnly fechaDesde, DateOnly fechaHasta, int? idAmbiente)
    {
        var query = _context.ReservaTurnos
            .AsNoTracking()
            .Where(rt => rt.Fecha >= fechaDesde && rt.Fecha <= fechaHasta)
            .Where(rt => rt.Reserva.Estado == "P" || rt.Reserva.Estado == "C")
            .AsQueryable();

        if (idAmbiente.HasValue)
            query = query.Where(rt => rt.Reserva.Llave.IdAmbiente == idAmbiente.Value);

        var registros = await query
            .Select(rt => new
            {
                rt.Fecha,
                rt.IdTurno,
                Turno = rt.Turno.Nombre,
                OrdenTurno = rt.Turno.Orden,
                IdAmbiente = rt.Reserva.Llave.IdAmbiente
            })
            .ToListAsync();

        return registros
            .GroupBy(x => new { x.Fecha, x.IdTurno, x.Turno, x.OrdenTurno })
            .Select(g => new OcupacionTurnoItem
            {
                Fecha = g.Key.Fecha,
                IdTurno = g.Key.IdTurno,
                Turno = g.Key.Turno,
                OrdenTurno = g.Key.OrdenTurno,
                TotalReservas = g.Count(),
                TotalAmbientes = g.Select(x => x.IdAmbiente).Distinct().Count()
            })
            .OrderBy(x => x.Fecha)
            .ThenBy(x => x.OrdenTurno)
            .ToList();
    }

    private async Task<List<DesempenoOperadorItem>> ObtenerDesempenoOperadoresAsync(DateTime? fechaDesde, DateTime? fechaHasta)
    {
        var usuarios = await _context.Usuarios
            .AsNoTracking()
            .Include(u => u.Persona)
            .Include(u => u.Rol)
            .Where(u => u.Estado == "A")
            .ToListAsync();

        var prestamosQuery = _context.Prestamos.AsNoTracking().AsQueryable();
        var reservasQuery = _context.Reservas.AsNoTracking().AsQueryable();

        if (fechaDesde.HasValue)
        {
            var desde = DateTime.SpecifyKind(fechaDesde.Value.Date, DateTimeKind.Utc);
            prestamosQuery = prestamosQuery.Where(p => p.FechaHoraPrestamo >= desde);
            reservasQuery = reservasQuery.Where(r => r.FechaInicio >= desde);
        }

        if (fechaHasta.HasValue)
        {
            var hasta = DateTime.SpecifyKind(fechaHasta.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            prestamosQuery = prestamosQuery.Where(p => p.FechaHoraPrestamo <= hasta);
            reservasQuery = reservasQuery.Where(r => r.FechaInicio <= hasta);
        }

        var prestamos = await prestamosQuery
            .Select(p => new
            {
                p.IdUsuario,
                p.Estado,
                p.FechaHoraDevolucionEsperada,
                p.FechaHoraDevolucionReal
            })
            .ToListAsync();

        var reservas = await reservasQuery
            .Select(r => new { r.IdUsuario, r.Estado })
            .ToListAsync();

        var ahora = DateTime.UtcNow;

        var resultado = new List<DesempenoOperadorItem>();

        foreach (var usuario in usuarios)
        {
            var prestamosUsuario = prestamos.Where(p => p.IdUsuario == usuario.IdUsuario).ToList();
            var reservasUsuario = reservas.Where(r => r.IdUsuario == usuario.IdUsuario).ToList();

            var puntuales = 0;
            var tardios = 0;

            foreach (var prestamo in prestamosUsuario.Where(x => x.FechaHoraDevolucionEsperada.HasValue))
            {
                var referencia = prestamo.FechaHoraDevolucionReal
                    ?? ((prestamo.Estado == "A" || prestamo.Estado == "V") ? ahora : (DateTime?)null);

                if (!referencia.HasValue)
                    continue;

                if (referencia.Value <= prestamo.FechaHoraDevolucionEsperada!.Value)
                    puntuales++;
                else
                    tardios++;
            }

            var evaluados = puntuales + tardios;
            var cumplimiento = evaluados > 0 ? Math.Round(puntuales * 100.0 / evaluados, 1) : 0;

            var confirmadas = reservasUsuario.Count(r => r.Estado == "C");
            var canceladas = reservasUsuario.Count(r => r.Estado == "X");
            var tasaConfirmacion = reservasUsuario.Count > 0 ? Math.Round(confirmadas * 100.0 / reservasUsuario.Count, 1) : 0;

            var totalActividad = prestamosUsuario.Count + reservasUsuario.Count;
            if (totalActividad == 0)
                continue;

            var scoreActividad = Math.Min(100, totalActividad * 5.0);
            var indice = Math.Round((scoreActividad * 0.35) + (cumplimiento * 0.45) + (tasaConfirmacion * 0.20), 1);

            resultado.Add(new DesempenoOperadorItem
            {
                IdUsuario = usuario.IdUsuario,
                Operador = $"{usuario.Persona.Nombres} {usuario.Persona.Apellidos}",
                Rol = usuario.Rol?.NombreRol ?? "-",
                TotalPrestamos = prestamosUsuario.Count,
                PrestamosPuntuales = puntuales,
                PrestamosTardios = tardios,
                TotalReservas = reservasUsuario.Count,
                ReservasConfirmadas = confirmadas,
                ReservasCanceladas = canceladas,
                TotalActividad = totalActividad,
                CumplimientoPrestamosPct = cumplimiento,
                TasaConfirmacionReservasPct = tasaConfirmacion,
                IndiceDesempeno = indice
            });
        }

        return resultado
            .OrderByDescending(x => x.IndiceDesempeno)
            .ThenByDescending(x => x.TotalActividad)
            .ThenBy(x => x.Operador)
            .ToList();
    }

    private async Task<List<RiesgoLlaveItem>> ObtenerRiesgoLlavesAsync(int? idAmbiente, int top)
    {
        var llavesQuery = _context.Llaves
            .AsNoTracking()
            .Include(l => l.Ambiente)
            .Where(l => l.Estado != "I")
            .AsQueryable();

        if (idAmbiente.HasValue)
            llavesQuery = llavesQuery.Where(l => l.IdAmbiente == idAmbiente.Value);

        var llaves = await llavesQuery
            .OrderBy(l => l.Codigo)
            .ToListAsync();

        if (!llaves.Any())
            return new List<RiesgoLlaveItem>();

        var idsLlave = llaves.Select(l => l.IdLlave).ToList();
        var ahora = DateTime.UtcNow;

        var prestamos = await _context.Prestamos
            .AsNoTracking()
            .Where(p => idsLlave.Contains(p.IdLlave))
            .Select(p => new
            {
                p.IdLlave,
                p.Estado,
                p.FechaHoraDevolucionEsperada,
                p.FechaHoraDevolucionReal
            })
            .ToListAsync();

        var reservasActivas = await _context.Reservas
            .AsNoTracking()
            .Where(r => idsLlave.Contains(r.IdLlave) && (r.Estado == "P" || r.Estado == "C"))
            .GroupBy(r => r.IdLlave)
            .Select(g => new { IdLlave = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.IdLlave, x => x.Total);

        var alertas = await _context.AlertasNotificaciones
            .AsNoTracking()
            .Where(a => a.IdLlave.HasValue && idsLlave.Contains(a.IdLlave.Value))
            .Select(a => new
            {
                IdLlave = a.IdLlave!.Value,
                a.TipoAlerta,
                a.Leida
            })
            .ToListAsync();

        var resumenPrestamos = prestamos
            .GroupBy(p => p.IdLlave)
            .ToDictionary(
                g => g.Key,
                g => new
                {
                    Total = g.Count(),
                    Activos = g.Count(x => x.Estado == "A"),
                    Vencidos = g.Count(x =>
                        x.Estado == "V" ||
                        (x.Estado == "A" && x.FechaHoraDevolucionEsperada.HasValue && x.FechaHoraDevolucionEsperada.Value < ahora))
                });

        var resumenAlertas = alertas
            .GroupBy(a => a.IdLlave)
            .ToDictionary(
                g => g.Key,
                g => new
                {
                    Pendientes = g.Count(x => !x.Leida),
                    Perdida = g.Count(x => x.TipoAlerta.Equals("PERDIDA", StringComparison.OrdinalIgnoreCase))
                });

        var resultado = llaves.Select(llave =>
        {
            var estadisticaPrestamo = resumenPrestamos.GetValueOrDefault(llave.IdLlave);
            var estadisticaAlerta = resumenAlertas.GetValueOrDefault(llave.IdLlave);

            var totalPrestamos = estadisticaPrestamo?.Total ?? 0;
            var prestamosActivos = estadisticaPrestamo?.Activos ?? 0;
            var prestamosVencidos = estadisticaPrestamo?.Vencidos ?? 0;
            var alertasPendientes = estadisticaAlerta?.Pendientes ?? 0;
            var alertasPerdida = estadisticaAlerta?.Perdida ?? 0;
            var totalReservasActivas = reservasActivas.GetValueOrDefault(llave.IdLlave, 0);

            var puntaje = (totalPrestamos * 1.8)
                        + (prestamosVencidos * 20)
                        + (alertasPendientes * 12)
                        + (alertasPerdida * 25)
                        + (totalReservasActivas * 4)
                        + (llave.Estado == "P" ? 10 : 0);

            puntaje = Math.Round(Math.Min(100, puntaje), 1);

            return new RiesgoLlaveItem
            {
                IdLlave = llave.IdLlave,
                Codigo = llave.Codigo,
                Ambiente = llave.Ambiente?.Nombre ?? "-",
                Estado = llave.Estado,
                TotalPrestamos = totalPrestamos,
                PrestamosVencidos = prestamosVencidos,
                PrestamosActivos = prestamosActivos,
                AlertasPendientes = alertasPendientes,
                AlertasPerdida = alertasPerdida,
                ReservasActivas = totalReservasActivas,
                PuntajeRiesgo = puntaje,
                NivelRiesgo = ObtenerNivelRiesgo(puntaje)
            };
        });

        return resultado
            .OrderByDescending(x => x.PuntajeRiesgo)
            .ThenByDescending(x => x.PrestamosVencidos)
            .ThenBy(x => x.Codigo)
            .Take(top)
            .ToList();
    }

    private async Task<(List<SeguridadTrazaIntentoItem> Intentos, List<SeguridadTrazaAuditoriaItem> Auditorias)> ObtenerSeguridadTrazabilidadAsync(
        DateTime? fechaDesde,
        DateTime? fechaHasta,
        int take)
    {
        var desde = fechaDesde.HasValue
            ? DateTime.SpecifyKind(fechaDesde.Value.Date, DateTimeKind.Utc)
            : DateTime.SpecifyKind(DateTime.UtcNow.Date.AddDays(-15), DateTimeKind.Utc);

        var hasta = fechaHasta.HasValue
            ? DateTime.SpecifyKind(fechaHasta.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc)
            : DateTime.UtcNow;

        var intentos = await _context.IntentosAcceso
            .AsNoTracking()
            .Where(i => i.FechaHora >= desde && i.FechaHora <= hasta)
            .OrderByDescending(i => i.FechaHora)
            .Take(take)
            .Select(i => new SeguridadTrazaIntentoItem
            {
                FechaHora = i.FechaHora,
                NombreUsuario = i.NombreUsuario,
                Ip = string.IsNullOrWhiteSpace(i.Ip) ? "-" : i.Ip,
                Exitoso = i.Exitoso
            })
            .ToListAsync();

        var auditoriasRaw = await _context.Auditorias
            .AsNoTracking()
            .Include(a => a.Usuario)
            .Where(a => a.FechaHora >= desde && a.FechaHora <= hasta)
            .OrderByDescending(a => a.FechaHora)
            .Take(take)
            .Select(a => new
            {
                a.IdAuditoria,
                a.FechaHora,
                a.TablaAfectada,
                a.Operacion,
                Usuario = a.Usuario != null ? a.Usuario.NombreUsuario : "Sistema",
                a.DatosAnteriores,
                a.DatosNuevos
            })
            .ToListAsync();

        var auditorias = auditoriasRaw.Select(a => new SeguridadTrazaAuditoriaItem
        {
            IdAuditoria = a.IdAuditoria,
            FechaHora = a.FechaHora,
            TablaAfectada = a.TablaAfectada,
            Operacion = a.Operacion,
            Usuario = a.Usuario,
            Resumen = ResumirAuditoria(a.DatosAnteriores, a.DatosNuevos)
        }).ToList();

        return (intentos, auditorias);
    }

    private static string ObtenerNivelRiesgo(double puntaje)
    {
        if (puntaje >= 70)
            return "Alto";

        if (puntaje >= 40)
            return "Medio";

        return "Bajo";
    }

    private static string ResumirAuditoria(string? datosAnteriores, string? datosNuevos)
    {
        var texto = !string.IsNullOrWhiteSpace(datosNuevos)
            ? datosNuevos
            : (!string.IsNullOrWhiteSpace(datosAnteriores) ? datosAnteriores : "-");

        texto = texto
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Trim();

        return RecortarTexto(texto, 64);
    }

    private string ObtenerNombreUsuarioReporte()
    {
        var nombreCompleto = User.FindFirstValue("NombreCompleto");
        if (!string.IsNullOrWhiteSpace(nombreCompleto))
            return nombreCompleto;

        if (!string.IsNullOrWhiteSpace(User.Identity?.Name))
            return User.Identity!.Name!;

        return "Usuario del sistema";
    }

    private void ConstruirEncabezadoCorporativo(IContainer container, string tituloReporte, string usuarioReporte, DateTime fechaGeneracion)
    {
        container.Column(column =>
        {
            column.Item().Row(row =>
            {
                row.RelativeItem(2).Row(izquierda =>
                {
                    izquierda.ConstantItem(38)
                        .Height(38)
                        .Element(logo =>
                        {
                            if (_logoPdf is { Length: > 0 })
                            {
                                logo.Image(_logoPdf).FitArea();
                                return;
                            }

                            logo
                                .Background(Colors.Blue.Darken2)
                                .AlignCenter()
                                .AlignMiddle()
                                .Text("SGL")
                                .FontColor(Colors.White)
                                .SemiBold()
                                .FontSize(9);
                        });

                    izquierda.RelativeItem().PaddingLeft(8).Column(info =>
                    {
                        info.Item().Text(_nombreSistema).SemiBold().FontSize(10).FontColor(Colors.Blue.Darken3);
                    });
                });

                row.RelativeItem(3)
                    .AlignCenter()
                    .Text(tituloReporte)
                    .SemiBold()
                    .FontSize(15)
                    .FontColor(Colors.Blue.Darken3);

                row.RelativeItem(2).AlignRight().Column(info =>
                {
                    info.Item().AlignRight().Text($"Usuario: {usuarioReporte}").FontSize(8.5f).FontColor(Colors.Grey.Darken2);
                    info.Item().AlignRight().Text($"Fecha: {fechaGeneracion:dd/MM/yyyy HH:mm}").FontSize(8.5f).FontColor(Colors.Grey.Darken2);
                });
            });

            column.Item().PaddingTop(6).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
        });
    }

    private static byte[]? CargarLogoPdf(string contentRootPath)
    {
        try
        {
            var docsPath = Path.GetFullPath(Path.Combine(contentRootPath, "..", "..", "docs"));
            if (!Directory.Exists(docsPath))
                return null;

            var extensionesPermitidas = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".png",
                ".jpg",
                ".jpeg",
                ".webp",
                ".bmp"
            };

            var logoPath = Directory
                .EnumerateFiles(docsPath, "*", SearchOption.TopDirectoryOnly)
                .Where(path =>
                    Path.GetFileName(path).Contains("whatsapp", StringComparison.OrdinalIgnoreCase) &&
                    extensionesPermitidas.Contains(Path.GetExtension(path)))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();

            return logoPath is null ? null : System.IO.File.ReadAllBytes(logoPath);
        }
        catch
        {
            return null;
        }
    }

    private void ConstruirPieCorporativo(IContainer container, string resumen)
    {
        container.Column(column =>
        {
            column.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
            column.Item().PaddingTop(4).Row(row =>
            {
                row.RelativeItem().Text(resumen).FontSize(8.5f).FontColor(Colors.Grey.Darken1);
                row.RelativeItem().AlignRight().Text(text =>
                {
                    text.DefaultTextStyle(x => x.FontSize(8.5f).FontColor(Colors.Grey.Darken1));
                    text.Span("Página ");
                    text.CurrentPageNumber();
                    text.Span(" de ");
                    text.TotalPages();
                });
            });
        });
    }

    private static IContainer TablaCorporativa(IContainer container)
    {
        return container
            .Border(1)
            .BorderColor(Colors.Blue.Lighten2)
            .Background(Colors.White)
            .Padding(1);
    }

    private static IContainer CellHeader(IContainer container)
    {
        return container
            .Background(Colors.Blue.Darken2)
            .PaddingVertical(7)
            .PaddingHorizontal(6)
            .BorderBottom(1)
            .BorderRight(1)
            .BorderColor(Colors.Blue.Darken3)
            .DefaultTextStyle(x => x.SemiBold().FontColor(Colors.White).FontSize(9));
    }

    private static IContainer CellBody(IContainer container)
    {
        return container
            .PaddingVertical(6)
            .PaddingHorizontal(6)
            .BorderBottom(1)
            .BorderRight(1)
            .BorderColor(Colors.Grey.Lighten3)
            .DefaultTextStyle(x => x.FontSize(9).FontColor(Colors.Grey.Darken4));
    }

    private static void ConstruirGraficoTopPersonas(IContainer container, IReadOnlyList<TopPersonaReporteItem> data)
    {
        var maxTotal = Math.Max(1, data.Any() ? data.Max(x => x.Total) : 1);
        const float anchoBarra = 330f;

        container
            .Border(1)
            .BorderColor(Colors.Blue.Lighten2)
            .Padding(12)
            .Column(column =>
            {
                column.Spacing(10);

                column.Item()
                    .Text("Solicitudes por persona")
                    .SemiBold()
                    .FontSize(12)
                    .FontColor(Colors.Blue.Darken3);

                column.Item().Row(leyenda =>
                {
                    leyenda.Spacing(12);

                    leyenda.AutoItem().Row(x =>
                    {
                        x.AutoItem().Width(12).Height(12).Background(Colors.Blue.Darken2);
                        x.AutoItem().PaddingLeft(4).Text("Préstamos").FontSize(9).FontColor(Colors.Grey.Darken2);
                    });

                    leyenda.AutoItem().Row(x =>
                    {
                        x.AutoItem().Width(12).Height(12).Background(Colors.Cyan.Medium);
                        x.AutoItem().PaddingLeft(4).Text("Reservas").FontSize(9).FontColor(Colors.Grey.Darken2);
                    });
                });

                if (!data.Any())
                {
                    column.Item().PaddingTop(8)
                        .AlignCenter()
                        .Text("Sin datos para generar el gráfico.")
                        .FontColor(Colors.Grey.Darken1)
                        .FontSize(10);
                    return;
                }

                foreach (var item in data)
                {
                    var anchoPrestamos = (anchoBarra * item.Prestamos) / maxTotal;
                    var anchoReservas = (anchoBarra * item.Reservas) / maxTotal;
                    var anchoResto = Math.Max(0, anchoBarra - anchoPrestamos - anchoReservas);

                    column.Item().Row(row =>
                    {
                        row.RelativeItem(2)
                            .Text(RecortarTexto(item.Nombre, 34))
                            .FontSize(9)
                            .FontColor(Colors.Grey.Darken3);

                        row.ConstantItem(anchoBarra + 2)
                            .Height(16)
                            .Border(1)
                            .BorderColor(Colors.Grey.Lighten2)
                            .Row(barra =>
                            {
                                if (anchoPrestamos > 0)
                                    barra.ConstantItem(anchoPrestamos).Background(Colors.Blue.Darken2);

                                if (anchoReservas > 0)
                                    barra.ConstantItem(anchoReservas).Background(Colors.Cyan.Medium);

                                if (anchoResto > 0)
                                    barra.ConstantItem(anchoResto).Background(Colors.Grey.Lighten4);
                            });

                        row.ConstantItem(44)
                            .AlignRight()
                            .Text(item.Total.ToString())
                            .SemiBold()
                            .FontSize(9)
                            .FontColor(Colors.Grey.Darken3);
                    });
                }
            });
    }

    private static void ConstruirGraficoBarras(
        IContainer container,
        string titulo,
        IReadOnlyList<(string Etiqueta, double Valor, Color Color)> data,
        string textoSinDatos,
        string formatoValor)
    {
        var maxValor = Math.Max(1, data.Any() ? data.Max(x => x.Valor) : 1);
        const float anchoBarra = 330f;

        container
            .Border(1)
            .BorderColor(Colors.Blue.Lighten2)
            .Padding(12)
            .Column(column =>
            {
                column.Spacing(10);

                column.Item()
                    .Text(titulo)
                    .SemiBold()
                    .FontSize(12)
                    .FontColor(Colors.Blue.Darken3);

                if (!data.Any())
                {
                    column.Item().PaddingTop(8)
                        .AlignCenter()
                        .Text(textoSinDatos)
                        .FontColor(Colors.Grey.Darken1)
                        .FontSize(10);
                    return;
                }

                foreach (var item in data)
                {
                    var anchoValor = (float)((anchoBarra * item.Valor) / maxValor);
                    var anchoResto = Math.Max(0, anchoBarra - anchoValor);

                    column.Item().Row(row =>
                    {
                        row.RelativeItem(2)
                            .Text(RecortarTexto(item.Etiqueta, 34))
                            .FontSize(9)
                            .FontColor(Colors.Grey.Darken3);

                        row.ConstantItem(anchoBarra + 2)
                            .Height(16)
                            .Border(1)
                            .BorderColor(Colors.Grey.Lighten2)
                            .Row(barra =>
                            {
                                if (anchoValor > 0)
                                    barra.ConstantItem(anchoValor).Background(item.Color);

                                if (anchoResto > 0)
                                    barra.ConstantItem(anchoResto).Background(Colors.Grey.Lighten4);
                            });

                        row.ConstantItem(62)
                            .AlignRight()
                            .Text(item.Valor.ToString(formatoValor))
                            .SemiBold()
                            .FontSize(9)
                            .FontColor(Colors.Grey.Darken3);
                    });
                }
            });
    }

    private static void ConstruirGraficoCumplimientoSla(IContainer container, int aTiempo, int tarde, int vencidosSinDevolver)
    {
        var datos = new List<(string Etiqueta, double Valor, Color Color)>
        {
            ("A tiempo", aTiempo, Colors.Green.Darken2),
            ("Devuelto tarde", tarde, Colors.Red.Darken2),
            ("Vencido sin devolver", vencidosSinDevolver, Colors.Amber.Darken2)
        };

        ConstruirGraficoBarras(container,
            "Distribución de cumplimiento",
            datos,
            "Sin datos para graficar cumplimiento.",
            "0");
    }

    private static void ConstruirGraficoOcupacionTurnos(IContainer container, IReadOnlyList<OcupacionTurnoItem> data)
    {
        var porTurno = data
            .GroupBy(x => x.Turno)
            .Select(g => (Etiqueta: g.Key, Valor: (double)g.Sum(x => x.TotalReservas), Color: Colors.Cyan.Darken2))
            .OrderByDescending(x => x.Valor)
            .Take(10)
            .ToList();

        ConstruirGraficoBarras(container,
            "Bloques reservados por turno",
            porTurno,
            "Sin datos para graficar ocupación.",
            "0");
    }

    private static void ConstruirGraficoDesempenoOperadores(IContainer container, IReadOnlyList<DesempenoOperadorItem> data)
    {
        var ranking = data
            .OrderByDescending(x => x.IndiceDesempeno)
            .Take(10)
            .Select(x => (Etiqueta: x.Operador, Valor: x.IndiceDesempeno, Color: Colors.Blue.Darken2))
            .ToList();

        ConstruirGraficoBarras(container,
            "Índice de desempeño por operador (Top 10)",
            ranking,
            "Sin datos para graficar desempeño.",
            "0.0");
    }

    private static void ConstruirGraficoRiesgoLlaves(IContainer container, IReadOnlyList<RiesgoLlaveItem> data)
    {
        var ranking = data
            .OrderByDescending(x => x.PuntajeRiesgo)
            .Take(10)
            .Select(x =>
            {
                var color = x.NivelRiesgo switch
                {
                    "Alto" => Colors.Red.Darken2,
                    "Medio" => Colors.Amber.Darken2,
                    _ => Colors.Green.Darken2
                };

                return (Etiqueta: x.Codigo, Valor: x.PuntajeRiesgo, Color: color);
            })
            .ToList();

        ConstruirGraficoBarras(container,
            "Puntaje de riesgo por llave (Top 10)",
            ranking,
            "Sin datos para graficar riesgo.",
            "0.0");
    }

    private static void ConstruirGraficoSeguridadTrazabilidad(
        IContainer container,
        IReadOnlyList<SeguridadTrazaIntentoItem> intentos,
        IReadOnlyList<SeguridadTrazaAuditoriaItem> auditorias)
    {
        var exitosos = intentos.Count(x => x.Exitoso);
        var fallidos = intentos.Count - exitosos;

        var datosAcceso = new List<(string Etiqueta, double Valor, Color Color)>
        {
            ("Accesos exitosos", exitosos, Colors.Green.Darken2),
            ("Accesos fallidos", fallidos, Colors.Red.Darken2)
        };

        var datosAuditoria = auditorias
            .GroupBy(x => x.Operacion)
            .Select(g => (Etiqueta: g.Key, Valor: (double)g.Count(), Color: Colors.Blue.Darken2))
            .OrderByDescending(x => x.Valor)
            .Take(8)
            .ToList();

        container.Column(column =>
        {
            column.Spacing(14);

            column.Item().Element(c => ConstruirGraficoBarras(
                c,
                "Intentos de acceso por resultado",
                datosAcceso,
                "Sin intentos de acceso para graficar.",
                "0"));

            column.Item().Element(c => ConstruirGraficoBarras(
                c,
                "Eventos de auditoría por operación",
                datosAuditoria,
                "Sin eventos de auditoría para graficar.",
                "0"));
        });
    }

    private static string RecortarTexto(string valor, int maximo)
    {
        if (string.IsNullOrWhiteSpace(valor))
            return "-";

        var texto = valor.Trim();
        return texto.Length <= maximo ? texto : texto[..(maximo - 1)] + "…";
    }

    private static string TraducirEstadoReserva(string estado)
    {
        return estado switch
        {
            "P" => "Pendiente",
            "C" => "Confirmada",
            "U" => "Utilizada",
            "X" => "Cancelada",
            _ => estado
        };
    }

    private static string TraducirEstadoPrestamo(string estado)
    {
        return estado switch
        {
            "A" => "Activo",
            "D" => "Devuelto",
            "V" => "Vencido",
            "C" => "Cancelado",
            _ => estado
        };
    }

    private static string TraducirEstadoLlave(string estado)
    {
        return estado switch
        {
            "D" => "Disponible",
            "P" => "Prestada",
            "R" => "Reservada",
            "I" => "Inactiva",
            _ => estado
        };
    }
}
