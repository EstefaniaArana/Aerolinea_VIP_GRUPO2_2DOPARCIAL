using System.Globalization;

namespace MoldeMVC_Core.Models
{
    // Clase parcial: REGLAS DE NEGOCIO de la reserva (estados, expiración, cancelación)
    public partial class Reserva
    {
        // Supuesto DP-07: minutos para pagar antes de que la reserva pendiente expire
        public const int MinutosExpiracion = 15;

        // Transiciones de estado permitidas (PU-05). Diccionario: estado actual -> estados siguientes
        private static readonly Dictionary<string, string[]> Transiciones = new()
        {
            ["PENDIENTE"] = new[] { "CONFIRMADA", "CANCELADA", "EXPIRADA" },
            ["CONFIRMADA"] = new[] { "CANCELADA" },
            ["CANCELADA"] = Array.Empty<string>(),
            ["EXPIRADA"] = Array.Empty<string>()
        };

        private List<Asignacion> _asignaciones = new();
        private Compra? _compra;

        public List<Asignacion> Asignaciones => _asignaciones;
        public Compra? Compra => _compra;

        // ---------- Datos calculados ----------
        public decimal Total => _asignaciones.Where(a => a.Estado != "CANCELADA" && a.Estado != "LIBERADA").Sum(a => a.ImporteTramo);
        public string TotalTexto => "$ " + Total.ToString("N2", CultureInfo.InvariantCulture);
        public int CantidadPasajeros => _asignaciones.Select(a => a.PasajeroId).Distinct().Count();
        public List<Vuelo> Vuelos => _asignaciones.Where(a => a.Vuelo != null).Select(a => a.Vuelo!)
            .GroupBy(v => v.Id).Select(g => g.First()).OrderBy(v => v.Salida).ToList();
        public DateTime? FechaViaje => Vuelos.FirstOrDefault()?.FechaOperacion;
        public string FechaViajeTexto => FechaViaje?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "—";
        public string RutaTexto
        {
            get
            {
                var vuelos = Vuelos;
                if (vuelos.Count == 0) return "—";
                return vuelos[0].Ruta.Origen.CodigoIATA + " → " + string.Join(" → ", vuelos.Select(v => v.Ruta.Destino.CodigoIATA));
            }
        }
        public string EstadoCompra => _compra == null ? "Sin compra" : Reloj.Bonito(_compra.Estado);
        public string VenceTexto => FechaExpiracion?.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) ?? "—";

        // ---------- Reglas ----------
        public bool PuedeCambiarA(string nuevoEstado) =>
            Transiciones.TryGetValue(Estado, out var siguientes) && siguientes.Contains(nuevoEstado);

        public bool EstaVencida(DateTime ahora) => Estado == "PENDIENTE" && FechaExpiracion != null && FechaExpiracion < ahora;

        // RT-04: una reserva no está pagada por existir; solo se paga si está PENDIENTE y vigente
        public bool PuedePagar(DateTime ahora) => Estado == "PENDIENTE" && !EstaVencida(ahora);

        // Política de cancelación: devuelve el motivo por el que NO se puede cancelar, o null
        public string? MotivoNoCancelable(DateTime ahora)
        {
            if (!PuedeCambiarA("CANCELADA")) return "La reserva está " + Reloj.Bonito(Estado) + " y ya no se puede cancelar.";
            if (Vuelos.Any(v => v.Salida <= ahora)) return "Uno de los vuelos ya salió.";
            if (_asignaciones.Any(a => a.TieneCheckIn)) return "Ya existe check-in de un pasajero; acérquese al counter.";
            return null;
        }

        public static string GenerarCodigo(int idSql) => "RV" + idSql.ToString("00000000");

        // Une la reserva con sus asignaciones y su compra (ya enlazadas a vuelos y pasajeros)
        public void Enlazar(IEnumerable<Asignacion> asignaciones, Compra? compra)
        {
            _asignaciones = asignaciones.Where(a => a.ReservaId == Id)
                .OrderBy(a => a.Vuelo?.Salida).ThenBy(a => a.NumeroAsiento).ToList();
            _compra = compra;
        }

        // Prepara una reserva nueva PENDIENTE para un usuario
        public static Reserva Nueva(int idSql, string usuarioId, DateTime ahora) => new Reserva
        {
            IdSql = idSql,
            CodigoReserva = GenerarCodigo(idSql),
            UsuarioId = usuarioId,
            FechaCreacion = ahora,
            FechaExpiracion = ahora.AddMinutes(MinutosExpiracion),
            Estado = "PENDIENTE"
        };
    }
}
