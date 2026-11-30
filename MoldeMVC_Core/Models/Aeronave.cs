namespace MoldeMVC_Core.Models
{
    // Colección "aeronaves": el modelo y los asientos van EMBEBIDOS
    public partial class Aeronave
    {
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public string Matricula { get; set; } = "";
        public string Estado { get; set; } = "DISPONIBLE";
        public ModeloAeronave Modelo { get; set; } = new();
        public List<AsientoAeronave> Asientos { get; set; } = new();
    }

    public class ModeloAeronave
    {
        public int IdSql { get; set; } = 1;
        public string Fabricante { get; set; } = "Embraer";
        public string Nombre { get; set; } = "Phenom 300E";
        public int CapacidadAsientos { get; set; } = 7;
    }

    public class AsientoAeronave
    {
        public int NumeroAsiento { get; set; }
        public string Codigo { get; set; } = "";
        public int Fila { get; set; }
        public string Lado { get; set; } = "";
        public string Ubicacion { get; set; } = "";
    }
}
