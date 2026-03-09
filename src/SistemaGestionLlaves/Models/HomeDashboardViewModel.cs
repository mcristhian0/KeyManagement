namespace SistemaGestionLlaves.Models;

public class HomeDashboardViewModel
{
    public int TotalLlaves { get; set; }
    public int PrestamosActivos { get; set; }
    public int TotalAmbientesActivos { get; set; }
    public int AmbientesEnUso { get; set; }
    public int AmbientesDisponibles => Math.Max(TotalAmbientesActivos - AmbientesEnUso, 0);
    public int PorcentajeOcupacion => TotalAmbientesActivos == 0
        ? 0
        : (int)Math.Round((double)AmbientesEnUso * 100 / TotalAmbientesActivos);
    public DateTime FechaConsulta { get; set; } = DateTime.Now;

    public List<HomeActividadItemViewModel> ActividadReciente { get; set; } = new();
    public List<HomeAlertaItemViewModel> AlertasPendientes { get; set; } = new();
}

public class HomeActividadItemViewModel
{
    public string Persona { get; set; } = string.Empty;
    public string UsuarioRegistro { get; set; } = string.Empty;
    public string LlaveCodigo { get; set; } = string.Empty;
    public string Ambiente { get; set; } = string.Empty;
    public DateTime FechaHora { get; set; }
    public string EstadoTexto { get; set; } = string.Empty;
    public string EstadoBackground { get; set; } = "#f1f5f9";
    public string EstadoColor { get; set; } = "#64748b";
}

public class HomeAlertaItemViewModel
{
    public string Titulo { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
    public string IconClass { get; set; } = "bi-info-circle-fill";
    public string IconBackground { get; set; } = "#e2e8f0";
    public string IconColor { get; set; } = "#334155";
    public string FechaTexto { get; set; } = string.Empty;
}