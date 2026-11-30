using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLA 20 (reservas): vista consolidada para el administrador (RF-044).
    // La cancelación usa Reservas/Cancelar (misma regla para cliente y personal).
    [Authorize(Roles = RolesSistema.Admins)]
    public class ReservaController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public ReservaController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // GET: Reserva  -> @model List<Reserva>
        public async Task<IActionResult> Index(string? buscar, string? estado)
        {
            await _context.LiberarReservasVencidasAsync();
            var filtro = Builders<Reserva>.Filter.Empty;
            if (!string.IsNullOrWhiteSpace(buscar))
                filtro &= Builders<Reserva>.Filter.Eq(r => r.CodigoReserva, buscar.Trim().ToUpper());
            if (!string.IsNullOrEmpty(estado))
                filtro &= Builders<Reserva>.Filter.Eq(r => r.Estado, estado);

            var reservas = await _context.Reservas.Find(filtro).SortByDescending(r => r.IdSql).ToListAsync();
            ViewBag.Buscar = buscar;
            ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoReserva"), "Codigo", "Descripcion", estado);
            return View(await _context.EnlazarReservasAsync(reservas));
        }

        // GET: Reserva/Details/{id}  -> @model Reserva
        public async Task<IActionResult> Details(string? id)
        {
            var reserva = await _context.ReservaEnlazadaAsync(id);
            if (reserva == null) return NotFound();
            ViewBag.Motivo = reserva.MotivoNoCancelable(Reloj.Ahora);
            return View(reserva);
        }
    }
}
