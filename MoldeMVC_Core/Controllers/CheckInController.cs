using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLA 15: CHECK-IN en línea (MOD-07). El check-in queda EMBEBIDO en la asignación.
    [Authorize]
    public class CheckInController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public CheckInController(AerolineaMongoContext context)
        {
            _context = context;
        }

        private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        private bool EsPersonal => User.IsInRole(RolesSistema.Superusuario) || User.IsInRole(RolesSistema.Administrador) || User.IsInRole(RolesSistema.Counter);

        // GET: CheckIn?codigo=RV00000001&documento=1710000001  -> @model Reserva (o null si aún no busca)
        public async Task<IActionResult> Index(string? codigo, string? documento)
        {
            ViewBag.Codigo = codigo;
            ViewBag.Documento = documento;
            if (string.IsNullOrWhiteSpace(codigo) || string.IsNullOrWhiteSpace(documento))
                return View((Reserva?)null);

            var reserva = await BuscarAsync(codigo, documento);
            if (reserva == null)
            {
                ViewBag.Error = "No se encontró una reserva suya con ese código y documento.";
                return View((Reserva?)null);
            }
            ViewBag.Ahora = Reloj.Ahora;
            return View(reserva);
        }

        // POST: registra el check-in de los pasajeros elegidos
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirmar(string codigo, string documento, List<string> asignaciones)
        {
            var reserva = await BuscarAsync(codigo, documento);
            if (reserva == null)
            {
                TempData["Error"] = "No se encontró la reserva.";
                return RedirectToAction(nameof(Index));
            }
            if (asignaciones.Count == 0)
            {
                TempData["Error"] = "Seleccione al menos un pasajero.";
                return RedirectToAction(nameof(Index), new { codigo, documento });
            }

            var ahora = Reloj.Ahora;
            var elegidas = reserva.Asignaciones.Where(a => asignaciones.Contains(a.Id!)).ToList();
            // RF-035 / RT-05: se valida la elegibilidad de cada pasajero en el servidor
            var noElegible = elegidas.Select(a => a.MotivoNoElegibleCheckIn(reserva, ahora)).FirstOrDefault(m => m != null);
            if (elegidas.Count != asignaciones.Count || noElegible != null)
            {
                TempData["Error"] = noElegible ?? "Pasajero no válido para esta reserva (CP-021).";
                return RedirectToAction(nameof(Index), new { codigo, documento });
            }

            int idSql = await _context.SiguienteIdSqlEmbebidoAsync("checkIn");
            foreach (var a in elegidas)
            {
                // Filtro con CheckIn == null: evita un check-in duplicado si se envía dos veces
                await _context.Asignaciones.UpdateOneAsync(
                    x => x.Id == a.Id && x.CheckIn == null,
                    Builders<Asignacion>.Update.Set(x => x.CheckIn, new CheckInAsignacion { IdSql = idSql++, FechaRegistro = ahora, Estado = "COMPLETADO" }));
            }

            TempData["Ok"] = "Check-in completado para " + elegidas.Count + " pasajero(s) de la reserva " + reserva.CodigoReserva + ".";
            return RedirectToAction(nameof(Index), new { codigo, documento });
        }

        // Busca la reserva por código y verifica que el documento sea de uno de sus pasajeros
        private async Task<Reserva?> BuscarAsync(string? codigo, string? documento)
        {
            codigo = (codigo ?? "").Trim().ToUpper();
            documento = (documento ?? "").Trim().ToUpper();
            var encontrada = await _context.Reservas.Find(r => r.CodigoReserva == codigo).FirstOrDefaultAsync();
            if (encontrada == null) return null;
            if (encontrada.UsuarioId != UsuarioId && !EsPersonal) return null;   // CP-021: reserva ajena

            var reserva = (await _context.EnlazarReservasAsync(new List<Reserva> { encontrada }))[0];
            bool documentoValido = reserva.Asignaciones.Any(a => a.Pasajero?.NumeroDocumento == documento);
            return documentoValido ? reserva : null;
        }
    }
}
