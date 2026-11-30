namespace MoldeMVC_Core.Models
{
    // Colección "vuelos": la ruta (con origen/destino), la frecuencia y la aeronave van EMBEBIDAS.
    // Así Listar/Detalle no necesitan ningún JOIN.
    public partial class Vuelo
    {
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public DateTime FechaOperacion { get; set; }
        public string Estado { get; set; } = "PROGRAMADO";
        public RutaVuelo Ruta { get; set; } = new();
        public FrecuenciaVuelo Frecuencia { get; set; } = new();
        public AeronaveVuelo? Aeronave { get; set; }      // null = sin aeronave asignada
    }

    public class RutaVuelo
    {
        public string RutaId { get; set; } = "";
        public decimal TarifaReferencial { get; set; }
        public AeropuertoResumen Origen { get; set; } = new();
        public AeropuertoResumen Destino { get; set; } = new();
    }

    public class FrecuenciaVuelo
    {
        public int IdSql { get; set; }
        public int DiaSemana { get; set; }
        public string HoraSalida { get; set; } = "";
        public string HoraLlegada { get; set; } = "";
    }

    public class AeronaveVuelo
    {
        public string AeronaveId { get; set; } = "";
        public string Matricula { get; set; } = "";
        public string Modelo { get; set; } = "";
        public string Fabricante { get; set; } = "";
        public int CapacidadAsientos { get; set; }
    }
}
