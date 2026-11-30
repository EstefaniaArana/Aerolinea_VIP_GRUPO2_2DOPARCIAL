using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // MOD-09: asistencia de counter. Consulta reservas de cualquier cliente (RF-038).
    [Authorize(Roles = RolesSistema.Personal)]
    public class CounterController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public CounterController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // GET: Counter  -> @model List<Reserva>
        public async Task<IActionResult> Index(string? codigo, string? documento, string? estado)
        {
            await _context.LiberarReservasVencidasAsync();
            var filtro = Builders<Reserva>.Filter.Empty;
            if (!string.IsNullOrWhiteSpace(codigo))
                filtro &= Builders<Reserva>.Filter.Eq(r => r.CodigoReserva, codigo.Trim().ToUpper());
            if (!string.IsNullOrEmpty(estado))
                filtro &= Builders<Reserva>.Filter.Eq(r => r.Estado, estado);

            // Por documento: pasajero -> asignaciones -> reservas
            if (!string.IsNullOrWhiteSpace(documento))
            {
                var pasajero = await _context.Pasajeros.Find(p => p.NumeroDocumento == documento.Trim().ToUpper()).FirstOrDefaultAsync();
                var idsReservas = pasajero == null ? new List<string>()
                    : await _context.Asignaciones.Find(a => a.PasajeroId == pasajero.Id).Project(a => a.ReservaId).ToListAsync();
                filtro &= Builders<Reserva>.Filter.In(r => r.Id, idsReservas.Distinct());
            }

            var reservas = await _context.Reservas.Find(filtro).SortByDescending(r => r.IdSql).Limit(50).ToListAsync();
            ViewBag.Codigo = codigo;
            ViewBag.Documento = documento;
            ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoReserva"), "Codigo", "Descripcion", estado);
            return View(await _context.EnlazarReservasAsync(reservas));
        }
    }
}
