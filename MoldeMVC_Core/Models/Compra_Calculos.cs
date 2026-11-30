using System.Globalization;

namespace MoldeMVC_Core.Models
{
    // Clase parcial: REGLAS DE NEGOCIO de compras y pagos simulados (MOD-06, MOD-08)
    public partial class Compra
    {
        private Reserva? _reserva;
        public Reserva? Reserva => _reserva;
        public void Enlazar(Reserva? reserva) => _reserva = reserva;

        public string ImporteTexto => "$ " + Importe.ToString("N2", CultureInfo.InvariantCulture);

        // RT-04: está pagada solo si hay un pago APROBADO registrado
        public bool EstaPagada => Estado == "PAGADA" && Pagos.Any(p => p.Estado == "APROBADO");
        public int Intentos => Pagos.Count;

        // Prefijos de las marcas (catálogo MarcaTarjeta): diccionario marca -> prefijos
        private static readonly Dictionary<string, string[]> Prefijos = new()
        {
            ["AMEX"] = new[] { "34", "37" },
            ["DINERS"] = new[] { "36", "38", "300", "301", "302", "303", "304", "305" },
            ["MASTERCARD"] = new[] { "51", "52", "53", "54", "55", "22", "23", "24", "25", "26", "27" },
            ["VISA"] = new[] { "4" }
        };

        private static readonly Dictionary<string, int> Longitudes = new()
        {
            ["AMEX"] = 15, ["DINERS"] = 14, ["MASTERCARD"] = 16, ["VISA"] = 16
        };

        // Detecta la marca por el prefijo del número
        public static string? MarcaDe(string numero) =>
            Prefijos.FirstOrDefault(p => p.Value.Any(numero.StartsWith)).Key;

        // Validación del formulario de pago en el servidor. Devuelve los errores.
        public static List<string> ValidarTarjeta(string? metodo, string? marcaElegida, string? numero, string? titular, string? vencimiento, string? cvv)
        {
            var errores = new List<string>();
            numero = (numero ?? "").Replace(" ", "");
            if (metodo != "TARJETA_CREDITO" && metodo != "TARJETA_DEBITO")
                errores.Add("Seleccione el método de pago.");
            if (string.IsNullOrEmpty(marcaElegida) || !Prefijos.ContainsKey(marcaElegida))
                errores.Add("Seleccione la marca de la tarjeta.");
            string? marca = MarcaDe(numero);
            if (!numero.All(char.IsDigit) || marca == null)
                errores.Add("Número de tarjeta no reconocido (Visa, Mastercard, Amex o Diners).");
            else if (marcaElegida != null && Prefijos.ContainsKey(marcaElegida) && marca != marcaElegida)
                errores.Add("El número no corresponde a la marca elegida (" + marcaElegida + ").");
            else if (numero.Length != Longitudes[marca])
                errores.Add("La tarjeta " + marca + " debe tener " + Longitudes[marca] + " dígitos.");
            if (string.IsNullOrWhiteSpace(titular) || titular.Trim().Length < 3)
                errores.Add("Ingrese el nombre del titular.");
            if (!DateTime.TryParseExact("01/" + vencimiento, "dd/MM/yy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var venc)
                || venc.AddMonths(1) <= DateTime.Today)
                errores.Add("Vencimiento no válido o tarjeta caducada (formato MM/AA).");
            int largoCvv = marca == "AMEX" ? 4 : 3;
            if (string.IsNullOrEmpty(cvv) || cvv.Length != largoCvv || !cvv.All(char.IsDigit))
                errores.Add("El código de seguridad debe tener " + largoCvv + " dígitos.");
            return errores;
        }

        // Pago SIMULADO (académico): una tarjeta que termina en 0000 se rechaza, el resto se aprueba
        public static bool SimularAprobacion(string numero) => !numero.Replace(" ", "").EndsWith("0000");

        // Registra un intento de pago dentro de la compra (embebido)
        public Pago RegistrarPago(int idSql, string metodo, string numero, string titular, bool aprobado, DateTime ahora, string codigoReserva)
        {
            numero = numero.Replace(" ", "");
            var pago = new Pago
            {
                IdSql = idSql,
                FechaPago = ahora,
                Importe = Importe,
                Estado = aprobado ? "APROBADO" : "RECHAZADO",
                MetodoPago = metodo,
                MarcaTarjeta = MarcaDe(numero) ?? "VISA",
                UltimosCuatroDigitos = numero.Length >= 4 ? numero[^4..] : numero,  // nunca se guarda el número completo
                NombreTitular = titular.Trim().ToUpper(),
                CodigoOperacion = "SIM-" + codigoReserva + "-" + (Pagos.Count + 1).ToString("00"),
                EsSimulado = true,
                MensajeResultado = aprobado ? "Pago simulado aprobado." : "Pago simulado rechazado por el emisor."
            };
            Pagos.Add(pago);
            if (aprobado) Estado = "PAGADA";
            return pago;
        }

        // Emite la confirmación y el comprobante académico (RF-031)
        public void EmitirComprobantes(int primerIdSql, DateTime ahora)
        {
            Comprobantes.Add(new Comprobante { IdSql = primerIdSql, Tipo = "CONFIRMACION", Numero = "CNF-" + IdSql.ToString("000000"), FechaEmision = ahora, Estado = "EMITIDO" });
            Comprobantes.Add(new Comprobante { IdSql = primerIdSql + 1, Tipo = "FACTURA", Numero = "ACAD-" + IdSql.ToString("000000"), FechaEmision = ahora, Estado = "EMITIDO" });
        }

        // Anulación por cancelación: reversa pagos aprobados y emite nota de crédito
        public void Anular(int idSqlNota, DateTime ahora)
        {
            bool estabaPagada = EstaPagada;
            Estado = "ANULADA";
            foreach (var p in Pagos.Where(p => p.Estado == "APROBADO"))
            {
                p.Estado = "REVERSADO";
                p.MensajeResultado = "Pago simulado reversado por cancelación.";
            }
            foreach (var c in Comprobantes.Where(c => c.Tipo == "CONFIRMACION"))
                c.Estado = "ANULADO";
            if (estabaPagada)
                Comprobantes.Add(new Comprobante { IdSql = idSqlNota, Tipo = "NOTA_CREDITO", Numero = "NC-ACAD-" + IdSql.ToString("000000"), FechaEmision = ahora, Estado = "EMITIDO" });
        }
    }
}
