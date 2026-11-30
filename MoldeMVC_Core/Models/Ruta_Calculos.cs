using System.Globalization;

namespace MoldeMVC_Core.Models
{
    // Clase parcial: reglas de negocio de la ruta
    public partial class Ruta
    {
        public static readonly string[] Dias = { "", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo" };

        public string Texto => Origen.CodigoIATA + " → " + Destino.CodigoIATA;
        public string TextoLargo => Origen.Localidad + " → " + Destino.Localidad;
        public string TarifaTexto => "$ " + TarifaReferencial.ToString("N2", CultureInfo.InvariantCulture);

        // "Martes, Jueves, Sábado" (LINQ: distintos, ordenados y unidos)
        public string DiasTexto => DiasATexto(Frecuencias.Where(f => f.Activa).Select(f => f.DiaSemana));

        public static string DiasATexto(IEnumerable<int> dias) =>
            string.Join(", ", dias.Distinct().OrderBy(d => d).Where(d => d >= 1 && d <= 7).Select(d => Dias[d]));

        // RT-02: ¿la ruta opera ese día de la semana?
        public bool OperaEl(int diaSemana) => Activa && Frecuencias.Any(f => f.Activa && f.DiaSemana == diaSemana);

        // Texto de una frecuencia: "Martes 09:00 - 10:00"
        public static string TextoFrecuencia(FrecuenciaRuta f) =>
            Dias[Math.Clamp(f.DiaSemana, 0, 7)] + " " + Hora(f.HoraSalida) + " - " + Hora(f.HoraLlegada);

        public static string Hora(string? hora) => string.IsNullOrEmpty(hora) ? "" : (hora.Length >= 5 ? hora.Substring(0, 5) : hora);

        // Destinos a los que se llega desde un origen: directos y con UNA escala.
        // La escala solo vale si el mismo día el 2.º tramo sale 30 min después de llegar el 1.º.
        public static HashSet<string> DestinosAlcanzables(List<Ruta> rutas, string origenId)
        {
            var resultado = new HashSet<string>();
            var activas = rutas.Where(r => r.Activa).ToList();
            foreach (var r1 in activas.Where(r => r.Origen.AeropuertoId == origenId))
            {
                resultado.Add(r1.Destino.AeropuertoId);
                foreach (var r2 in activas.Where(r => r.Origen.AeropuertoId == r1.Destino.AeropuertoId && r.Destino.AeropuertoId != origenId))
                {
                    bool hayConexion = r1.Frecuencias.Where(f => f.Activa).Any(f1 =>
                        r2.Frecuencias.Any(f2 => f2.Activa && f2.DiaSemana == f1.DiaSemana
                            && TimeSpan.Parse(f2.HoraSalida) >= TimeSpan.Parse(f1.HoraLlegada).Add(TimeSpan.FromMinutes(Vuelo.MinutosConexion))));
                    if (hayConexion) resultado.Add(r2.Destino.AeropuertoId);
                }
            }
            return resultado;
        }

        // Deja las horas en formato "HH:mm:ss" (igual que los datos migrados)
        public void Normalizar()
        {
            foreach (var f in Frecuencias)
            {
                if (TimeSpan.TryParse(f.HoraSalida, out var s)) f.HoraSalida = s.ToString(@"hh\:mm\:ss");
                if (TimeSpan.TryParse(f.HoraLlegada, out var l)) f.HoraLlegada = l.ToString(@"hh\:mm\:ss");
            }
            Frecuencias = Frecuencias.OrderBy(f => f.DiaSemana).ThenBy(f => f.HoraSalida).ToList();
        }
    }
}
