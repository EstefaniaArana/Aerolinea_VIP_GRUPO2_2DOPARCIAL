using System.Globalization;

namespace MoldeMVC_Core.Models
{
    // Clase parcial: reglas de negocio del pasajero
    public partial class Pasajero
    {
        private List<Asignacion> _viajes = new();

        public string NombreCompleto => Apellidos + " " + Nombres;
        public string DocumentoTexto => TipoDocumento.Descripcion + ": " + NumeroDocumento;
        public string FechaNacimientoTexto => FechaNacimiento == null ? "No registrada" : FechaNacimiento.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        public string EdadTexto => Edad == null ? "—" : Edad + " años";
        public string CorreoTexto => string.IsNullOrWhiteSpace(Correo) ? "—" : Correo;
        public string TelefonoTexto => string.IsNullOrWhiteSpace(Telefono) ? "—" : Telefono;
        public string RegistroTexto => FechaRegistro.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
        public List<Asignacion> Viajes => _viajes;

        // Clave única del pasajero (tipo + número): sirve para detectar duplicados (RF-017)
        public string ClaveDocumento => TipoDocumento.Codigo + "|" + (NumeroDocumento ?? "").Trim().ToUpper();

        public int? Edad
        {
            get
            {
                if (FechaNacimiento == null) return null;
                var hoy = DateTime.Today;
                int edad = hoy.Year - FechaNacimiento.Value.Year;
                if (FechaNacimiento.Value.Date > hoy.AddYears(-edad)) edad--;
                return edad;
            }
        }

        // Une las asignaciones del pasajero con sus vuelos (Dictionary id -> vuelo)
        public void CalcularViajes(IEnumerable<Asignacion> asignaciones, Dictionary<string, Vuelo> vuelosPorId)
        {
            _viajes = asignaciones
                .Where(a => vuelosPorId.ContainsKey(a.VueloId))
                .Select(a => { a.Enlazar(this, vuelosPorId[a.VueloId]); return a; })
                .OrderBy(a => a.Vuelo!.Salida)
                .ToList();
        }

        // Valida una cédula ecuatoriana (módulo 10)
        public static bool CedulaValida(string cedula)
        {
            if (cedula.Length != 10 || !cedula.All(char.IsDigit)) return false;
            int provincia = int.Parse(cedula.Substring(0, 2));
            if (provincia < 1 || (provincia > 24 && provincia != 30)) return false;
            int suma = 0;
            for (int i = 0; i < 9; i++)
            {
                int d = (cedula[i] - '0') * (i % 2 == 0 ? 2 : 1);
                suma += d > 9 ? d - 9 : d;
            }
            int verificador = (10 - suma % 10) % 10;
            return verificador == cedula[9] - '0';
        }

        // Deja el texto limpio y la fecha lista para MongoDB
        public void Normalizar(Dictionary<string, string> tiposDocumento)
        {
            NumeroDocumento = (NumeroDocumento ?? "").Trim().ToUpper();
            Nombres = (Nombres ?? "").Trim();
            Apellidos = (Apellidos ?? "").Trim();
            Correo = string.IsNullOrWhiteSpace(Correo) ? null : Correo.Trim();
            Telefono = string.IsNullOrWhiteSpace(Telefono) ? null : Telefono.Trim();
            FechaNacimiento = Reloj.Normalizar(FechaNacimiento?.Date);
            TipoDocumento.Descripcion = tiposDocumento.GetValueOrDefault(TipoDocumento.Codigo, TipoDocumento.Codigo);
            if (FechaRegistro == default) FechaRegistro = Reloj.Ahora;
        }
    }
}
