using System.Security.Claims;

namespace MoldeMVC_Core.Models
{
    // Nombres de los 4 roles del sistema (se crean por código en Data/InicializadorIdentity.cs)
    public static class RolesSistema
    {
        public const string Superusuario = "Superusuario";
        public const string Administrador = "Administrador";
        public const string Counter = "Counter";
        public const string Pasajero = "Pasajero";

        // Cadenas para [Authorize(Roles = ...)]
        public const string Admins = "Superusuario,Administrador";
        public const string Personal = "Superusuario,Administrador,Counter";

        public static readonly string[] Todos = { Superusuario, Administrador, Counter, Pasajero };

        // REGLA DE SEGURIDAD: qué roles puede asignar quien está registrando/asignando.
        // Visitante -> solo Pasajero. Administrador -> Counter y Pasajero. Superusuario -> todos.
        public static List<string> RolesQuePuedeAsignar(ClaimsPrincipal usuario)
        {
            if (usuario.IsInRole(Superusuario))
                return Todos.ToList();
            if (usuario.IsInRole(Administrador))
                return new List<string> { Counter, Pasajero };
            return new List<string> { Pasajero };
        }
    }

    // Reloj del sistema: en MongoDB las fechas se guardan con la hora de Ecuador marcada como UTC
    // (así lo hacen los scripts 01 y 02). Todo el código usa este reloj para comparar fechas.
    public static class Reloj
    {
        public static DateTime Ahora => DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Utc);
        public static DateTime Hoy => DateTime.SpecifyKind(DateTime.Today, DateTimeKind.Utc);

        // Convierte una fecha que llega del formulario al formato que se guarda en MongoDB
        public static DateTime Normalizar(DateTime fecha) => DateTime.SpecifyKind(fecha, DateTimeKind.Utc);
        public static DateTime? Normalizar(DateTime? fecha) => fecha == null ? null : Normalizar(fecha.Value);

        // "PENDIENTE" -> "Pendiente"
        public static string Bonito(string? codigo)
        {
            if (string.IsNullOrEmpty(codigo)) return "";
            return char.ToUpper(codigo[0]) + codigo.Substring(1).ToLower().Replace("_", " ");
        }

        // Clase de Bootstrap según el estado (los estados también se muestran con texto)
        public static string ClaseEstado(string? estado) => estado switch
        {
            "CONFIRMADA" or "CONFIRMADO" or "PAGADA" or "APROBADO" or "EMITIDO" or "COMPLETADO" or "DISPONIBLE" or "ACTIVO" => "text-bg-success",
            "PENDIENTE" or "PROGRAMADO" => "text-bg-warning",
            "CANCELADA" or "CANCELADO" or "ANULADA" or "ANULADO" or "RECHAZADO" or "NO_DISPONIBLE" => "text-bg-danger",
            _ => "text-bg-secondary"
        };
    }
}
