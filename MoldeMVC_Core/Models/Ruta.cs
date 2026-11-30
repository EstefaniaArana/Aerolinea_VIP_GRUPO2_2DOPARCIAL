namespace MoldeMVC_Core.Models
{
    // Colección "rutas": origen, destino y frecuencias van EMBEBIDOS
    public partial class Ruta
    {
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public AeropuertoResumen Origen { get; set; } = new();
        public AeropuertoResumen Destino { get; set; } = new();
        public decimal TarifaReferencial { get; set; }
        public bool Activa { get; set; } = true;
        public List<FrecuenciaRuta> Frecuencias { get; set; } = new();
    }

    // Frecuencia (día y horario autorizado) embebida en la ruta
    public class FrecuenciaRuta
    {
        public int IdSql { get; set; }
        public int DiaSemana { get; set; }          // 1 = lunes ... 7 = domingo
        public string HoraSalida { get; set; } = "";  // "09:00:00"
        public string HoraLlegada { get; set; } = "";
        public bool Activa { get; set; } = true;
    }
}
