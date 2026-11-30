namespace MoldeMVC_Core.Models
{
    // Clase parcial: reglas de negocio de la aeronave
    public partial class Aeronave
    {
        // RT-01: capacidad máxima de la flota
        public const int CapacidadMaxima = 7;

        public bool EstaDisponible => Estado == "DISPONIBLE";
        public string Texto => Matricula + " · " + Modelo.Fabricante + " " + Modelo.Nombre;

        // Distribución fija del Phenom 300E (la misma de los datos migrados)
        private static readonly (string Codigo, int Fila, string Lado, string Ubicacion)[] Distribucion =
        {
            ("1D", 1, "D", "Fila 1, lado derecho, ventanilla (junto a la cabina de mando)"),
            ("2D", 2, "D", "Fila 2, lado derecho, ventanilla"),
            ("2I", 2, "I", "Fila 2, lado izquierdo, ventanilla (después de la puerta)"),
            ("3D", 3, "D", "Fila 3, lado derecho, ventanilla"),
            ("3I", 3, "I", "Fila 3, lado izquierdo, ventanilla"),
            ("4D", 4, "D", "Fila 4, lado derecho, ventanilla (junto al baño)"),
            ("4I", 4, "I", "Fila 4, lado izquierdo, ventanilla")
        };

        // Arma los asientos según la capacidad (si aún no tiene)
        public void GenerarAsientos()
        {
            int capacidad = Math.Clamp(Modelo.CapacidadAsientos, 1, CapacidadMaxima);
            Asientos = Distribucion.Take(capacidad).Select((d, i) => new AsientoAeronave
            {
                NumeroAsiento = i + 1,
                Codigo = d.Codigo,
                Fila = d.Fila,
                Lado = d.Lado,
                Ubicacion = d.Ubicacion
            }).ToList();
        }

        // Copia resumida que se embebe en cada vuelo
        public AeronaveVuelo ComoResumen() => new AeronaveVuelo
        {
            AeronaveId = Id ?? "",
            Matricula = Matricula,
            Modelo = Modelo.Nombre,
            Fabricante = Modelo.Fabricante,
            CapacidadAsientos = Modelo.CapacidadAsientos
        };

        // Diccionario número de asiento -> código ("1D", "2I"...)
        public Dictionary<int, string> CodigosPorNumero() => Asientos.ToDictionary(a => a.NumeroAsiento, a => a.Codigo);

        public void Normalizar() => Matricula = (Matricula ?? "").Trim().ToUpper();
    }
}
