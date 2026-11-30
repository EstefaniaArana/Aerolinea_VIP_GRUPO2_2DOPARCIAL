namespace MoldeMVC_Core.Models
{
    // Clase parcial: reglas del itinerario (RF-052, PU-03 continuidad de tramos)
    public partial class Itinerario
    {
        private List<Vuelo> _vuelos = new();

        // Vuelos de los tramos, en orden
        public List<Vuelo> Vuelos => _vuelos;
        public string RecorridoTexto => _vuelos.Count == 0 ? "" :
            _vuelos[0].Ruta.Origen.CodigoIATA + " → " + string.Join(" → ", _vuelos.Select(v => v.Ruta.Destino.CodigoIATA));

        // Une los tramos con sus vuelos usando un diccionario id -> vuelo
        public void Enlazar(Dictionary<string, Vuelo> vuelosPorId)
        {
            _vuelos = Tramos.OrderBy(t => t.Orden)
                .Where(t => vuelosPorId.ContainsKey(t.VueloId))
                .Select(t => vuelosPorId[t.VueloId])
                .ToList();
        }

        // PU-03: el destino de cada tramo debe ser el origen del siguiente y respetar la conexión
        public static List<string> ValidarContinuidad(List<Vuelo> vuelosEnOrden)
        {
            var errores = new List<string>();
            if (vuelosEnOrden.Count == 0)
                errores.Add("Seleccione al menos un vuelo.");
            for (int i = 0; i + 1 < vuelosEnOrden.Count; i++)
            {
                var a = vuelosEnOrden[i];
                var b = vuelosEnOrden[i + 1];
                if (a.Ruta.Destino.AeropuertoId != b.Ruta.Origen.AeropuertoId)
                    errores.Add("El tramo " + (i + 2) + " (" + b.RutaTexto + ") no sale de donde llega el tramo " + (i + 1) + " (" + a.RutaTexto + ").");
                else if (b.Salida < a.Llegada.AddMinutes(Vuelo.MinutosConexion))
                    errores.Add("El tramo " + (i + 2) + " sale antes de " + Vuelo.MinutosConexion + " minutos de la llegada del tramo " + (i + 1) + ".");
            }
            return errores;
        }

        // Arma los tramos a partir de los ids de vuelo en orden
        public void ArmarTramos(List<string> vueloIds, int primerIdSql)
        {
            Tramos = vueloIds.Select((id, i) => new TramoItinerario { IdSql = primerIdSql + i, Orden = i + 1, VueloId = id }).ToList();
        }
    }
}
