namespace MoldeMVC_Core.Models
{
    // Colección "itinerarios": los tramos van EMBEBIDOS y cada tramo REFERENCIA un vuelo (VueloId)
    public partial class Itinerario
    {
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public string Referencia { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string Estado { get; set; } = "ACTIVO";
        public List<TramoItinerario> Tramos { get; set; } = new();
    }

    public class TramoItinerario
    {
        public int IdSql { get; set; }
        public int Orden { get; set; }
        public string VueloId { get; set; } = "";
    }
}
