namespace MoldeMVC_Core.Models
{
    // Colección "asignaciones" (ReservaPasajeroVuelo de SQL): reserva + pasajero + vuelo por REFERENCIA.
    // El check-in (1 a 1) va EMBEBIDO.
    public partial class Asignacion
    {
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public string ReservaId { get; set; } = "";
        public string PasajeroId { get; set; } = "";
        public string VueloId { get; set; } = "";
        public int NumeroAsiento { get; set; }
        public decimal ImporteTramo { get; set; }
        public string Estado { get; set; } = "PENDIENTE";
        public DateTime FechaAsignacion { get; set; }
        public CheckInAsignacion? CheckIn { get; set; }
    }

    public class CheckInAsignacion
    {
        public int IdSql { get; set; }
        public DateTime FechaRegistro { get; set; }
        public string Estado { get; set; } = "COMPLETADO";
    }
}
