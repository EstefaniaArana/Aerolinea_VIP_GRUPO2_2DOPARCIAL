namespace MoldeMVC_Core.Models
{
    // Colección "compras": pagos y comprobantes van EMBEBIDOS; ReservaId es REFERENCIA
    public partial class Compra
    {
        public string? Id { get; set; }
        public int IdSql { get; set; }
        public string ReservaId { get; set; } = "";
        public DateTime FechaCompra { get; set; }
        public decimal Importe { get; set; }
        public string Moneda { get; set; } = "USD";
        public string Estado { get; set; } = "PENDIENTE";
        public string ClaveIdempotencia { get; set; } = "";
        public List<Pago> Pagos { get; set; } = new();
        public List<Comprobante> Comprobantes { get; set; } = new();
    }

    public class Pago
    {
        public int IdSql { get; set; }
        public DateTime FechaPago { get; set; }
        public decimal Importe { get; set; }
        public string Estado { get; set; } = "PENDIENTE";
        public string MetodoPago { get; set; } = "";
        public string MarcaTarjeta { get; set; } = "";
        public string UltimosCuatroDigitos { get; set; } = "";
        public string? NombreTitular { get; set; }
        public string CodigoOperacion { get; set; } = "";
        public bool EsSimulado { get; set; } = true;
        public string? MensajeResultado { get; set; }
    }

    public class Comprobante
    {
        public int IdSql { get; set; }
        public string Tipo { get; set; } = "";
        public string Numero { get; set; } = "";
        public DateTime FechaEmision { get; set; }
        public string Estado { get; set; } = "EMITIDO";
    }
}
