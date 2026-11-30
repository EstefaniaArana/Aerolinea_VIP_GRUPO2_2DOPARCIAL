using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLA 18 (itinerarios): tramos embebidos que referencian vuelos (RF-052)
    [Authorize(Roles = RolesSistema.Admins)]
    public class ItinerarioController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public ItinerarioController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // GET: Itinerario
        public async Task<IActionResult> Index()
        {
            var itinerarios = await _context.Itinerarios.Find(FilterDefinition<Itinerario>.Empty).SortByDescending(i => i.IdSql).ToListAsync();
            await EnlazarAsync(itinerarios);
            return View(itinerarios);
        }

        // GET: Itinerario/Details/5  (tramos en el orden correcto)
        public async Task<IActionResult> Details(string? id)
        {
            var itinerario = await BuscarAsync(id);
            if (itinerario == null) return NotFound();
            await EnlazarAsync(new List<Itinerario> { itinerario });
            return View(itinerario);
        }

        // GET: Itinerario/Create
        public async Task<IActionResult> Create()
        {
            await CargarVuelosAsync(new List<string>());
            return View(new Itinerario());
        }

        // POST: Itinerario/Create   (vuelosIds en el orden de los tramos)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Referencia,Nombre,Estado")] Itinerario itinerario, List<string> vuelosIds)
        {
            await ValidarAsync(itinerario, vuelosIds);
            if (!ModelState.IsValid) { await CargarVuelosAsync(vuelosIds); return View(itinerario); }

            itinerario.IdSql = await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Itinerarios);
            itinerario.ArmarTramos(vuelosIds.Where(v => !string.IsNullOrEmpty(v)).ToList(), await SiguienteTramoAsync());
            await _context.Itinerarios.InsertOneAsync(itinerario);
            TempData["Ok"] = "Itinerario creado.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Itinerario/Edit/5
        public async Task<IActionResult> Edit(string? id)
        {
            var itinerario = await BuscarAsync(id);
            if (itinerario == null) return NotFound();
            await CargarVuelosAsync(itinerario.Tramos.OrderBy(t => t.Orden).Select(t => t.VueloId).ToList());
            return View(itinerario);
        }

        // POST: Itinerario/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("Id,IdSql,Referencia,Nombre,Estado")] Itinerario itinerario, List<string> vuelosIds)
        {
            if (id != itinerario.Id) return NotFound();
            await ValidarAsync(itinerario, vuelosIds);
            if (!ModelState.IsValid) { await CargarVuelosAsync(vuelosIds); return View(itinerario); }

            itinerario.ArmarTramos(vuelosIds.Where(v => !string.IsNullOrEmpty(v)).ToList(), await SiguienteTramoAsync());
            await _context.Itinerarios.ReplaceOneAsync(i => i.Id == id, itinerario);
            TempData["Ok"] = "Itinerario actualizado.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Itinerario/Delete/5
        public async Task<IActionResult> Delete(string? id)
        {
            var itinerario = await BuscarAsync(id);
            if (itinerario == null) return NotFound();
            await EnlazarAsync(new List<Itinerario> { itinerario });
            return View(itinerario);
        }

        // POST: Itinerario/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            await _context.Itinerarios.DeleteOneAsync(i => i.Id == id);
            TempData["Ok"] = "Itinerario eliminado.";
            return RedirectToAction(nameof(Index));
        }

        // ---------- Ayudas ----------
        private async Task ValidarAsync(Itinerario itinerario, List<string> vuelosIds)
        {
            itinerario.Referencia = (itinerario.Referencia ?? "").Trim().ToUpper();
            if (await _context.Itinerarios.CountDocumentsAsync(i => i.Referencia == itinerario.Referencia && i.Id != itinerario.Id) > 0)
                ModelState.AddModelError("Referencia", "Ya existe un itinerario con esa referencia.");

            var ids = vuelosIds.Where(v => !string.IsNullOrEmpty(v)).ToList();
            if (ids.Distinct().Count() != ids.Count)
                ModelState.AddModelError("", "Un vuelo no puede repetirse en el itinerario.");
            var vuelos = (await _context.Vuelos.Find(Builders<Vuelo>.Filter.In(v => v.Id, ids)).ToListAsync()).ToDictionary(v => v.Id!);
            if (ids.Any(i => !vuelos.ContainsKey(i)))
                ModelState.AddModelError("", "Uno de los vuelos no existe (RF-048).");
            else
                Itinerario.ValidarContinuidad(ids.Select(i => vuelos[i]).ToList()).ForEach(e => ModelState.AddModelError("", e));
        }

        private async Task EnlazarAsync(List<Itinerario> itinerarios)
        {
            var ids = itinerarios.SelectMany(i => i.Tramos).Select(t => t.VueloId).Distinct();
            var vuelos = (await _context.Vuelos.Find(Builders<Vuelo>.Filter.In(v => v.Id, ids)).ToListAsync()).ToDictionary(v => v.Id!);
            itinerarios.ForEach(i => i.Enlazar(vuelos));
        }

        private async Task<int> SiguienteTramoAsync()
        {
            var todos = await _context.Itinerarios.Find(FilterDefinition<Itinerario>.Empty).ToListAsync();
            return todos.SelectMany(i => i.Tramos).Select(t => t.IdSql).DefaultIfEmpty(0).Max() + 1;
        }

        // Lista de vuelos para los 4 selectores de tramo (ViewBag.Seleccionados guarda el orden)
        private async Task CargarVuelosAsync(List<string> seleccionados)
        {
            var vuelos = await _context.Vuelos.Find(v => v.Estado != "CANCELADO").SortByDescending(v => v.FechaOperacion).Limit(200).ToListAsync();
            ViewBag.Vuelos = vuelos.OrderBy(v => v.Salida).Select(v => new SelectListItem(v.Texto, v.Id)).ToList();
            ViewBag.Seleccionados = seleccionados;
        }

        private async Task<Itinerario?> BuscarAsync(string? id) =>
            AerolineaMongoContext.IdValido(id) ? await _context.Itinerarios.Find(i => i.Id == id).FirstOrDefaultAsync() : null;
    }
}
