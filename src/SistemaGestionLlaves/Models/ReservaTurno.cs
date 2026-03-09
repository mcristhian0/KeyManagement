namespace SistemaGestionLlaves.Models;

/// <summary>
/// Detalle de turnos reservados por día para una reserva.
/// </summary>
public class ReservaTurno
{
    public int IdReservaTurno { get; set; }

    public int IdReserva { get; set; }
    public DateOnly Fecha { get; set; }
    public int IdTurno { get; set; }

    public Reserva Reserva { get; set; } = null!;
    public Turno Turno { get; set; } = null!;
}