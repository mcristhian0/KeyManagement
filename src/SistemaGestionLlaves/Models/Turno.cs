using System.ComponentModel.DataAnnotations;

namespace SistemaGestionLlaves.Models;

/// <summary>
/// Catálogo de turnos disponibles para reservas.
/// </summary>
public class Turno
{
    public int IdTurno { get; set; }

    [Required, MaxLength(80)]
    public string Nombre { get; set; } = string.Empty;

    public TimeOnly HoraInicio { get; set; }
    public TimeOnly HoraFin { get; set; }

    public int Orden { get; set; }

    public bool EsJornadaCompleta { get; set; } = false;

    /// <summary>Estado: A=Activo, I=Inactivo</summary>
    [Required, MaxLength(1)]
    public string Estado { get; set; } = "A";

    public ICollection<ReservaTurno> ReservaTurnos { get; set; } = new List<ReservaTurno>();
}