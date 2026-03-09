using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaGestionLlaves.Data;
using SistemaGestionLlaves.Models;
using SistemaGestionLlaves.Security;

namespace SistemaGestionLlaves.Controllers;

[Authorize(Roles = AppRoles.Todos)]
public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly ApplicationDbContext _context;

    public HomeController(ILogger<HomeController> logger, ApplicationDbContext context)
    {
        _logger = logger;
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var totalLlaves = await _context.Llaves.CountAsync();
        var prestamosActivos = await _context.Prestamos.CountAsync(p => p.Estado == "A");
        var totalAmbientesActivos = await _context.Ambientes.CountAsync(a => a.Estado == "A");

        var ambientesEnUso = await _context.Prestamos
            .Where(p => p.Estado == "A")
            .Select(p => p.Llave.IdAmbiente)
            .Union(
                _context.Reservas
                    .Where(r => r.Estado == "P" || r.Estado == "C")
                    .Select(r => r.Llave.IdAmbiente)
            )
            .Distinct()
            .CountAsync();

        var actividadRaw = await _context.Prestamos
            .AsNoTracking()
            .Include(p => p.Persona)
            .Include(p => p.Usuario)
            .Include(p => p.Llave)
                .ThenInclude(l => l.Ambiente)
            .OrderByDescending(p => p.FechaHoraPrestamo)
            .Take(8)
            .Select(p => new
            {
                Persona = p.Persona.Nombres + " " + p.Persona.Apellidos,
                Usuario = p.Usuario.NombreUsuario,
                p.Llave.Codigo,
                Ambiente = p.Llave.Ambiente != null ? p.Llave.Ambiente.Nombre : "Sin ambiente",
                p.FechaHoraPrestamo,
                p.Estado
            })
            .ToListAsync();

        var alertasRaw = await _context.AlertasNotificaciones
            .AsNoTracking()
            .Where(a => !a.Leida)
            .OrderByDescending(a => a.FechaGenerada)
            .Select(a => new
            {
                a.TipoAlerta,
                a.Mensaje,
                a.FechaGenerada
            })
            .ToListAsync();

        var actividad = actividadRaw
            .Select(item =>
            {
                var estado = ObtenerConfigEstado(item.Estado);

                return new HomeActividadItemViewModel
                {
                    Persona = item.Persona,
                    UsuarioRegistro = "Registrado por " + item.Usuario,
                    LlaveCodigo = item.Codigo,
                    Ambiente = item.Ambiente,
                    FechaHora = item.FechaHoraPrestamo,
                    EstadoTexto = estado.Texto,
                    EstadoBackground = estado.Background,
                    EstadoColor = estado.Color
                };
            })
            .ToList();

        var alertas = alertasRaw
            .Select(item =>
            {
                var alerta = ObtenerConfigAlerta(item.TipoAlerta);

                return new HomeAlertaItemViewModel
                {
                    Titulo = alerta.Titulo,
                    Mensaje = item.Mensaje,
                    IconClass = alerta.Icono,
                    IconBackground = alerta.Background,
                    IconColor = alerta.Color,
                    FechaTexto = FormatearTiempoRelativo(item.FechaGenerada)
                };
            })
            .ToList();

        var model = new HomeDashboardViewModel
        {
            TotalLlaves = totalLlaves,
            PrestamosActivos = prestamosActivos,
            TotalAmbientesActivos = totalAmbientesActivos,
            AmbientesEnUso = ambientesEnUso,
            FechaConsulta = DateTime.Now,
            ActividadReciente = actividad,
            AlertasPendientes = alertas
        };

        return View(model);
    }

    [AllowAnonymous]
    public IActionResult Error()
    {
        return View();
    }

    private static (string Texto, string Background, string Color) ObtenerConfigEstado(string estado)
    {
        return estado switch
        {
            "A" => ("Prestado", "#fef3c7", "#92400e"),
            "D" => ("Devuelto", "#dcfce7", "#166534"),
            "V" => ("Vencido", "#fee2e2", "#991b1b"),
            "C" => ("Cancelado", "#dbeafe", "#1e40af"),
            _ => (estado, "#f1f5f9", "#64748b")
        };
    }

    private static (string Titulo, string Icono, string Background, string Color) ObtenerConfigAlerta(string tipo)
    {
        return tipo.ToUpperInvariant() switch
        {
            "VENCIMIENTO" => ("Préstamo vencido", "bi-exclamation-triangle-fill", "#fee2e2", "#991b1b"),
            "PERDIDA" => ("Llave reportada", "bi-slash-circle-fill", "#fee2e2", "#991b1b"),
            "DEVOLUCION" => ("Devolución registrada", "bi-check-circle-fill", "#dcfce7", "#166534"),
            "RESERVA" => ("Reserva en seguimiento", "bi-clock-history", "#fef3c7", "#92400e"),
            _ => ("Alerta del sistema", "bi-info-circle-fill", "#e2e8f0", "#334155")
        };
    }

    private static string FormatearTiempoRelativo(DateTime fecha)
    {
        var fechaLocal = fecha.Kind == DateTimeKind.Utc ? fecha.ToLocalTime() : fecha;
        var diferencia = DateTime.Now - fechaLocal;

        if (diferencia.TotalMinutes < 1)
            return "hace segundos";

        if (diferencia.TotalHours < 1)
            return $"hace {(int)diferencia.TotalMinutes} min";

        if (diferencia.TotalHours < 24)
            return $"hace {(int)diferencia.TotalHours} h";

        if (diferencia.TotalDays < 2)
            return "ayer";

        return fechaLocal.ToString("dd/MM/yyyy HH:mm");
    }
}
