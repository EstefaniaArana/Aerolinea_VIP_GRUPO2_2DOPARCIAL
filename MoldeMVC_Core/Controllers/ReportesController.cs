using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLA 21: reportes de ocupación (RF-045) y actividad comercial (RF-046)
    [Authorize(Roles = RolesSistema.Admins)]
    public class ReportesController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public ReportesController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // GET: Reportes  -> @model List<Vuelo>
        public async Task<IActionResult> Index(DateTime? desde, DateTime? hasta, string? rutaId)
        {
            var (vuelos, inicio, fin) = await ConsultarAsync(desde, hasta, rutaId);

            // Actividad comercial del período (compras por fecha de compra)
            var compras = await _context.Compras.Find(
                Builders<Compra>.Filter.Gte(c => c.FechaCompra, inicio) & Builders<Compra>.Filter.Lt(c => c.FechaCompra, fin.AddDays(1))).ToListAsync();
            ViewBag.ComprasPorEstado = compras.GroupBy(c => c.Estado).ToDictionary(g => g.Key, g => g.Count());
            ViewBag.TotalVendido = compras.Where(c => c.Estado == "PAGADA").Sum(c => c.Importe);
            ViewBag.PagosPorEstado = compras.SelectMany(c => c.Pagos).GroupBy(p => p.Estado).ToDictionary(g => g.Key, g => g.Count());

            // Ocupación por ruta (diccionario ruta -> % promedio)
            ViewBag.OcupacionPorRuta = vuelos.Where(v => v.TieneAeronave).GroupBy(v => v.RutaTexto)
                .ToDictionary(g => g.Key, g => Math.Round(g.Average(v => v.PorcentajeOcupacion), 1));

            ViewBag.Rutas = new SelectList((await _context.Rutas.Find(FilterDefinition<Ruta>.Empty).ToListAsync()).Select(r => new { r.Id, r.Texto }), "Id", "Texto", rutaId);
            ViewBag.Desde = inicio.ToString("yyyy-MM-dd");
            ViewBag.Hasta = fin.ToString("yyyy-MM-dd");
            ViewBag.RutaId = rutaId;
            return View(vuelos);
        }

        // GET: Reportes/Exportar  -> archivo CSV
        public async Task<IActionResult> Exportar(DateTime? desde, DateTime? hasta, string? rutaId)
        {
            var (vuelos, _, _) = await ConsultarAsync(desde, hasta, rutaId);
            var csv = new StringBuilder("Codigo;Fecha;Ruta;Horario;Aeronave;Capacidad;Ocupados;Disponibles;Ocupacion%;Estado\n");
            foreach (var v in vuelos)
                csv.AppendLine(string.Join(";", v.Codigo, v.FechaTexto, v.RutaTexto, v.HorarioTexto, v.Aeronave?.Matricula ?? "-",
                    v.Capacidad, v.AsientosOcupados, v.AsientosDisponibles, v.PorcentajeOcupacion.ToString(CultureInfo.InvariantCulture), v.Estado));
            return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), "text/csv", "ocupacion_vuelos.csv");
        }

        private async Task<(List<Vuelo>, DateTime, DateTime)> ConsultarAsync(DateTime? desde, DateTime? hasta, string? rutaId)
        {
            var inicio = Reloj.Normalizar((desde ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-2)).Date);
            var fin = Reloj.Normalizar((hasta ?? DateTime.Today.AddMonths(1)).Date);
            if (fin < inicio) (inicio, fin) = (fin, inicio);

            var filtro = Builders<Vuelo>.Filter.Gte(v => v.FechaOperacion, inicio) & Builders<Vuelo>.Filter.Lte(v => v.FechaOperacion, fin);
            if (AerolineaMongoContext.IdValido(rutaId))
                filtro &= Builders<Vuelo>.Filter.Eq(v => v.Ruta.RutaId, rutaId);
            return (await _context.VuelosConOcupacionAsync(filtro), inicio, fin);
        }
    }
}
