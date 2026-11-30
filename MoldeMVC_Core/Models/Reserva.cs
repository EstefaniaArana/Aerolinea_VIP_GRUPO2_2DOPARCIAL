namespace MoldeMVC_Core.Models
{
    // Colección "reservas". UsuarioId es el Id de AspNetUsers (SQL Server), sin relación física.
    public partial class Reserva
    {
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public string? CodigoReserva { get; set; }
        public string UsuarioId { get; set; } = "";
        public DateTime FechaCreacion { get; set; }
        public DateTime? FechaExpiracion { get; set; }
        public string Estado { get; set; } = "PENDIENTE";
    }
}
