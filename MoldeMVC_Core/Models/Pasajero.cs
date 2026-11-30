namespace MoldeMVC_Core.Models
{
    // Colección "pasajeros": el tipo de documento va EMBEBIDO
    public partial class Pasajero
    {
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public TipoDocumento TipoDocumento { get; set; } = new();
        public string NumeroDocumento { get; set; } = "";
        public string Nombres { get; set; } = "";
        public string Apellidos { get; set; } = "";
        public DateTime? FechaNacimiento { get; set; }
        public string? Correo { get; set; }
        public string? Telefono { get; set; }
        public DateTime FechaRegistro { get; set; }
    }

    public class TipoDocumento
    {
        public string Codigo { get; set; } = "CEDULA";
        public string Descripcion { get; set; } = "Cédula de identidad";
    }
}
