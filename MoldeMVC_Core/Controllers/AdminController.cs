using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLA 17 + MOD-12: panel del administrador / DASHBOARD con indicadores reales de MongoDB
    [Authorize(Roles = RolesSistema.Admins)]
    public class AdminController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public AdminController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // GET: Admin  -> @model List<Vuelo> (próximos vuelos con su ocupación)
        public async Task<IActionResult> Index(DateTime? desde, DateTime? hasta)
        {
            await _context.LiberarReservasVencidasAsync();
            var inicio = Reloj.Normalizar((desde ?? DateTime.Today).Date);
            var fin = Reloj.Normalizar((hasta ?? DateTime.Today.AddDays(30)).Date);

            var proximos = await _context.VuelosConOcupacionAsync(
                Builders<Vuelo>.Filter.Gte(v => v.FechaOperacion, inicio) & Builders<Vuelo>.Filter.Lte(v => v.FechaOperacion, fin));

            // Indicadores (conteos asíncronos en MongoDB)
            ViewBag.ReservasPendientes = await _context.Reservas.CountDocumentsAsync(r => r.Estado == "PENDIENTE");
            ViewBag.ReservasConfirmadas = await _context.Reservas.CountDocumentsAsync(r => r.Estado == "CONFIRMADA");
            ViewBag.Pasajeros = await _context.Pasajeros.CountDocumentsAsync(FilterDefinition<Pasajero>.Empty);

            var compras = await _context.Compras.Find(c => c.Estado == "PAGADA").SortByDescending(c => c.FechaCompra).ToListAsync();
            ViewBag.Ventas = compras.Sum(c => c.Importe);
            ViewBag.ComprasRecientes = compras.Take(5).ToList();

            // Estado de la flota: diccionario estado -> cantidad
            var aeronaves = await _context.Aeronaves.Find(FilterDefinition<Aeronave>.Empty).SortBy(a => a.Matricula).ToListAsync();
            ViewBag.Flota = aeronaves;
            ViewBag.OcupacionPromedio = proximos.Where(v => v.TieneAeronave).Select(v => v.PorcentajeOcupacion).DefaultIfEmpty(0).Average();
            ViewBag.Desde = inicio.ToString("yyyy-MM-dd");
            ViewBag.Hasta = fin.ToString("yyyy-MM-dd");
            return View(proximos);
        }
    }
}
