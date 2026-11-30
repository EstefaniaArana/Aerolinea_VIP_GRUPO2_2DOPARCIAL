namespace MoldeMVC_Core.Models
{
    // Clase parcial: reglas y cálculos del aeropuerto (no se guardan en MongoDB: son de solo lectura)
    public partial class Aeropuerto
    {
        // "Quito (UIO)" para las listas desplegables
        public string Texto => Localidad + " (" + CodigoIATA + ")";

        // Copia resumida que se embebe en rutas y vuelos
        public AeropuertoResumen ComoResumen() => new AeropuertoResumen
        {
            AeropuertoId = Id ?? "",
            CodigoIATA = CodigoIATA,
            Nombre = Nombre,
            Localidad = Localidad
        };

        // Deja el código en mayúsculas antes de guardar
        public void Normalizar()
        {
            CodigoIATA = (CodigoIATA ?? "").Trim().ToUpper();
            Nombre = (Nombre ?? "").Trim();
            Localidad = (Localidad ?? "").Trim();
        }
    }
}
