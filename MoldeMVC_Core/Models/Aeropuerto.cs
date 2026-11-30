namespace MoldeMVC_Core.Models
{
    // Colección "aeropuertos"
    public partial class Aeropuerto
    {
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public string CodigoIATA { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string Localidad { get; set; } = "";
        public bool Activo { get; set; } = true;
    }

    // Copia resumida de un aeropuerto que va embebida dentro de rutas y vuelos
    public class AeropuertoResumen
    {
        public string AeropuertoId { get; set; } = "";
        public string CodigoIATA { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string Localidad { get; set; } = "";
    }
}
