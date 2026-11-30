namespace MoldeMVC_Core.Models
{
    // Colección "catalogos": los 14 catálogos de SQL en una sola colección (campo Tipo)
    public partial class Catalogo
    {
        public string? Id { get; set; }
        public string Tipo { get; set; } = "";
        public string Codigo { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public bool? OcupaInventario { get; set; }
        public string? EstadoVisual { get; set; }

        // Solo para el tipo "MarcaTarjeta" (validación del formulario de pago)
        public int? LongitudNumero { get; set; }
        public int? LongitudCodigoSeguridad { get; set; }
    }

    // Colección "datosEmisor": datos que aparecen en los comprobantes
    public partial class DatosEmisor
    {
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public string NombreComercial { get; set; } = "";
        public string Identificacion { get; set; } = "";
        public string Direccion { get; set; } = "";
        public string? Telefono { get; set; }
        public string? Correo { get; set; }
        public string LeyendaComprobante { get; set; } = "";
    }
}
