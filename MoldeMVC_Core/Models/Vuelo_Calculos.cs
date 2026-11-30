using System.Globalization;

namespace MoldeMVC_Core.Models
{
    // Clase parcial: REGLAS DE NEGOCIO del vuelo.
    // Las propiedades calculadas son de solo lectura y los datos calculados se guardan
    // en campos privados, por eso MongoDB no los guarda (no hace falta [BsonIgnore]).
    public partial class Vuelo
    {
        // Tiempo mínimo de conexión entre tramos (supuesto DP-10)
        public const int MinutosConexion = 30;

        private int _ocupados;
        private List<AsientoVuelo> _asientos = new();
        private Vuelo? _conexion;

        // ---------- Datos calculados ----------
        public string Codigo => "VIP" + IdSql.ToString("00000");
        public DateTime Salida => FechaOperacion.Date + Hora(Frecuencia.HoraSalida);
        public DateTime Llegada => FechaOperacion.Date + Hora(Frecuencia.HoraLlegada);
        public bool TieneAeronave => Aeronave != null;
        public int Capacidad => Aeronave?.CapacidadAsientos ?? 0;
        public int AsientosOcupados => _ocupados;
        public int AsientosDisponibles => Math.Max(0, Capacidad - _ocupados);
        public decimal Precio => Ruta.TarifaReferencial;
        public List<AsientoVuelo> Asientos => _asientos;
        public Vuelo? Conexion => _conexion;           // segundo tramo (viaje con escala)

        public string RutaTexto => Ruta.Origen.CodigoIATA + " → " + Ruta.Destino.CodigoIATA;
        public string CiudadesTexto => Ruta.Origen.Localidad + " → " + Ruta.Destino.Localidad;
        public string FechaTexto => FechaOperacion.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        public string DiaTexto => DiaSemanaDe(FechaOperacion) is int d ? global::MoldeMVC_Core.Models.Ruta.Dias[d] : "";
        public string HorarioTexto => Salida.ToString("HH:mm") + " - " + Llegada.ToString("HH:mm");
        public string PrecioTexto => "$ " + Precio.ToString("N2", CultureInfo.InvariantCulture);
        public string AeronaveTexto => Aeronave == null ? "Sin aeronave asignada" : Aeronave.Matricula + " · " + Aeronave.Fabricante + " " + Aeronave.Modelo;
        public string DisponibilidadTexto => TieneAeronave ? AsientosDisponibles + " de " + Capacidad : "Sin aeronave";
        public string ClaseDisponibilidad => !TieneAeronave ? "text-bg-secondary" : AsientosDisponibles == 0 ? "text-bg-danger" : AsientosDisponibles <= 3 ? "text-bg-warning" : "text-bg-success";
        public string Texto => FechaTexto + " " + Salida.ToString("HH:mm") + " · " + RutaTexto;
        public string Franja => Salida.Hour < 12 ? "Mañana" : Salida.Hour < 18 ? "Tarde" : "Noche";
        public int PorcentajeOcupacion => Capacidad == 0 ? 0 : (int)Math.Round(_ocupados * 100.0 / Capacidad);

        // 1 = lunes ... 7 = domingo (como en la colección rutas)
        public static int DiaSemanaDe(DateTime fecha) => ((int)fecha.DayOfWeek + 6) % 7 + 1;

        private static TimeSpan Hora(string? hora) => TimeSpan.TryParse(hora, out var t) ? t : TimeSpan.Zero;

        // ---------- REGLA: ¿se puede vender? ----------
        // Devuelve el motivo por el que NO se puede reservar, o null si se puede.
        public string? MotivoNoVendible(int pasajeros, DateTime ahora)
        {
            if (Estado == "CANCELADO") return "Vuelo cancelado.";
            if (!TieneAeronave) return "Sin aeronave asignada: sus asientos no pueden reservarse.";
            if (Estado != "PROGRAMADO" && Estado != "CONFIRMADO") return "El vuelo no admite reservas en su estado actual.";
            if (Salida <= ahora) return "El vuelo ya salió.";
            if (AsientosDisponibles <= 0) return "Sin asientos disponibles.";
            if (AsientosDisponibles < pasajeros) return "Solo quedan " + AsientosDisponibles + " asientos: no alcanzan para " + pasajeros + " pasajero(s).";
            if (Conexion != null) return Conexion.MotivoNoVendible(pasajeros, ahora);
            return null;
        }

        // ---------- Cálculo de ocupación con DICCIONARIO + LINQ ----------
        // Cuenta los asientos que ocupan inventario (PENDIENTE/CONFIRMADA) de cada vuelo de la lista
        public static void CalcularOcupacion(IEnumerable<Vuelo> vuelos, IEnumerable<Asignacion> asignacionesQueOcupan)
        {
            Dictionary<string, int> ocupadosPorVuelo = asignacionesQueOcupan
                .GroupBy(a => a.VueloId)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var vuelo in vuelos)
            {
                vuelo._ocupados = ocupadosPorVuelo.GetValueOrDefault(vuelo.Id ?? "", 0);
                vuelo._conexion?.AsignarOcupados(ocupadosPorVuelo.GetValueOrDefault(vuelo._conexion.Id ?? "", 0));
            }
        }

        private void AsignarOcupados(int n) => _ocupados = n;

        // Mapa de asientos: DISPONIBLE (verde), RESERVADO (morado) u OCUPADO (rojo)
        // estadosVisuales sale del catálogo EstadoAsignacion: código -> estado visual
        public void CalcularAsientos(Aeronave? aeronave, IEnumerable<Asignacion> asignacionesQueOcupan, Dictionary<string, string> estadosVisuales)
        {
            Dictionary<int, string> estadoPorAsiento = asignacionesQueOcupan
                .Where(a => a.VueloId == Id)
                .GroupBy(a => a.NumeroAsiento)
                .ToDictionary(g => g.Key, g => estadosVisuales.GetValueOrDefault(g.First().Estado, "OCUPADO"));

            _ocupados = estadoPorAsiento.Count;
            _asientos = aeronave == null
                ? new List<AsientoVuelo>()
                : aeronave.Asientos.OrderBy(a => a.NumeroAsiento).Select(a => new AsientoVuelo
                {
                    VueloId = Id ?? "",
                    NumeroAsiento = a.NumeroAsiento,
                    Codigo = a.Codigo,
                    Fila = a.Fila,
                    Lado = a.Lado,
                    Ubicacion = a.Ubicacion,
                    EstadoVisual = estadoPorAsiento.GetValueOrDefault(a.NumeroAsiento, "DISPONIBLE")
                }).ToList();
        }

        // Une un primer tramo con su conexión (viaje con escala)
        public void AsignarConexion(Vuelo segundo) => _conexion = segundo;

        // ¿el segundo vuelo sirve como conexión de este?
        public bool ConectaCon(Vuelo segundo) =>
            Ruta.Destino.AeropuertoId == segundo.Ruta.Origen.AeropuertoId
            && segundo.Salida >= Llegada.AddMinutes(MinutosConexion);

        // ---------- REGLAS DE PROGRAMACIÓN (RT-01, RT-02, RT-03, RF-019, RF-020) ----------
        // otrosVuelos = vuelos de la misma fecha. Devuelve la lista de errores (vacía = válido).
        public List<string> ValidarProgramacion(Ruta ruta, Aeronave? aeronave, IEnumerable<Vuelo> otrosVuelos)
        {
            var errores = new List<string>();

            // RT-02: la frecuencia debe pertenecer a la ruta y coincidir con el día de la fecha
            if (!ruta.Activa)
                errores.Add("La ruta está inactiva.");
            if (!ruta.Frecuencias.Any(f => f.IdSql == Frecuencia.IdSql && f.Activa))
                errores.Add("La frecuencia elegida no pertenece a la ruta o está inactiva.");
            if (DiaSemanaDe(FechaOperacion) != Frecuencia.DiaSemana)
                errores.Add("La fecha " + FechaTexto + " es " + global::MoldeMVC_Core.Models.Ruta.Dias[DiaSemanaDe(FechaOperacion)]
                    + ", pero la frecuencia opera los " + global::MoldeMVC_Core.Models.Ruta.Dias[Math.Clamp(Frecuencia.DiaSemana, 0, 7)] + " (RT-02).");

            // No se repite la misma frecuencia en la misma fecha
            if (otrosVuelos.Any(v => v.Id != Id && v.Estado != "CANCELADO" && v.Frecuencia.IdSql == Frecuencia.IdSql && v.FechaOperacion.Date == FechaOperacion.Date))
                errores.Add("Ya existe un vuelo programado para esa frecuencia y fecha.");

            if (aeronave != null)
            {
                // RF-020: aeronave no disponible
                if (!aeronave.EstaDisponible)
                    errores.Add("La aeronave " + aeronave.Matricula + " no está disponible.");
                // RT-01: máximo 7 asientos
                if (aeronave.Modelo.CapacidadAsientos > Models.Aeronave.CapacidadMaxima)
                    errores.Add("La aeronave supera la capacidad máxima de 7 asientos.");
                // RT-03 / RF-019: sin solapamiento horario de la misma aeronave
                var choque = otrosVuelos.FirstOrDefault(v => v.Id != Id && v.Estado != "CANCELADO"
                    && v.Aeronave?.AeronaveId == aeronave.Id
                    && v.Salida < Llegada && Salida < v.Llegada);
                if (choque != null)
                    errores.Add("La aeronave " + aeronave.Matricula + " ya vuela " + choque.RutaTexto + " de " + choque.HorarioTexto + " (RT-03).");
            }
            return errores;
        }

        public void Normalizar() => FechaOperacion = Reloj.Normalizar(FechaOperacion.Date);
    }

    // Un asiento del mapa de un vuelo (se calcula, no se guarda)
    public class AsientoVuelo
    {
        public string VueloId { get; set; } = "";
        public int NumeroAsiento { get; set; }
        public string Codigo { get; set; } = "";
        public int Fila { get; set; }
        public string Lado { get; set; } = "";
        public string Ubicacion { get; set; } = "";
        public string EstadoVisual { get; set; } = "DISPONIBLE";
        public bool Libre => EstadoVisual == "DISPONIBLE";
        public string EstadoTexto => EstadoVisual == "DISPONIBLE" ? "Libre" : EstadoVisual == "RESERVADO" ? "Reservado" : "Ocupado";
        public string ClaseEstado => EstadoVisual == "DISPONIBLE" ? "asiento-libre" : EstadoVisual == "RESERVADO" ? "asiento-reservado" : "asiento-ocupado";
    }
}
