using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLA 19: administración de aeronaves (RF-041). Modelo y asientos embebidos.
    [Authorize(Roles = RolesSistema.Admins)]
    public class AeronaveController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public AeronaveController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // GET: Aeronave
        public async Task<IActionResult> Index()
        {
            var aeronaves = await _context.Aeronaves.Find(FilterDefinition<Aeronave>.Empty).SortBy(a => a.Matricula).ToListAsync();
            // Revisar asignaciones: vuelos futuros por aeronave (diccionario matrícula -> cantidad)
            var futuros = await _context.Vuelos.Find(v => v.FechaOperacion >= Reloj.Hoy && v.Aeronave != null).ToListAsync();
            ViewBag.VuelosFuturos = futuros.GroupBy(v => v.Aeronave!.AeronaveId).ToDictionary(g => g.Key, g => g.Count());
            return View(aeronaves);
        }

        // GET: Aeronave/Details/5  (incluye asientos y próximas asignaciones)
        public async Task<IActionResult> Details(string? id)
        {
            var aeronave = await BuscarAsync(id);
            if (aeronave == null) return NotFound();
            ViewBag.Vuelos = await _context.Vuelos.Find(v => v.Aeronave != null && v.Aeronave.AeronaveId == id && v.FechaOperacion >= Reloj.Hoy)
                .SortBy(v => v.FechaOperacion).Limit(20).ToListAsync();
            return View(aeronave);
        }

        // GET: Aeronave/Create
        public IActionResult Create()
        {
            CargarEstados();
            return View(new Aeronave());
        }

        // POST: Aeronave/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Matricula,Estado,Modelo")] Aeronave aeronave)
        {
            aeronave.Normalizar();
            if (await _context.Aeronaves.CountDocumentsAsync(a => a.Matricula == aeronave.Matricula) > 0)
                ModelState.AddModelError("Matricula", "Ya existe una aeronave con esa matrícula.");
            if (!ModelState.IsValid) { CargarEstados(); return View(aeronave); }

            aeronave.IdSql = await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Aeronaves);
            aeronave.GenerarAsientos();
            await _context.Aeronaves.InsertOneAsync(aeronave);
            TempData["Ok"] = "Aeronave registrada con " + aeronave.Asientos.Count + " asientos.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Aeronave/Edit/5
        public async Task<IActionResult> Edit(string? id)
        {
            var aeronave = await BuscarAsync(id);
            if (aeronave == null) return NotFound();
            CargarEstados();
            return View(aeronave);
        }

        // POST: Aeronave/Edit/5  (se modifica matrícula, estado y modelo; los asientos se conservan)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("Id,IdSql,Matricula,Estado,Modelo")] Aeronave aeronave)
        {
            if (id != aeronave.Id) return NotFound();
            var actual = await BuscarAsync(id);
            if (actual == null) return NotFound();

            aeronave.Normalizar();
            if (await _context.Aeronaves.CountDocumentsAsync(a => a.Matricula == aeronave.Matricula && a.Id != id) > 0)
                ModelState.AddModelError("Matricula", "Ya existe una aeronave con esa matrícula.");
            if (!ModelState.IsValid) { CargarEstados(); return View(aeronave); }

            aeronave.Asientos = actual.Asientos;
            if (aeronave.Modelo.CapacidadAsientos != actual.Asientos.Count)
                aeronave.GenerarAsientos();
            await _context.Aeronaves.ReplaceOneAsync(a => a.Id == id, aeronave);
            // Actualiza la copia embebida en los vuelos futuros
            await _context.Vuelos.UpdateManyAsync(v => v.Aeronave != null && v.Aeronave.AeronaveId == id && v.FechaOperacion >= Reloj.Hoy,
                Builders<Vuelo>.Update.Set(v => v.Aeronave, aeronave.ComoResumen()));
            TempData["Ok"] = "Aeronave actualizada.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Aeronave/Delete/5
        public async Task<IActionResult> Delete(string? id)
        {
            var aeronave = await BuscarAsync(id);
            return aeronave == null ? NotFound() : View(aeronave);
        }

        // POST: Aeronave/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (await _context.Vuelos.CountDocumentsAsync(v => v.Aeronave != null && v.Aeronave.AeronaveId == id) > 0)
            {
                TempData["Error"] = "No se puede eliminar: la aeronave tiene vuelos. Márquela como NO_DISPONIBLE.";
                return RedirectToAction(nameof(Index));
            }
            await _context.Aeronaves.DeleteOneAsync(a => a.Id == id);
            TempData["Ok"] = "Aeronave eliminada.";
            return RedirectToAction(nameof(Index));
        }

        private void CargarEstados() =>
            ViewBag.Estados = new SelectList(new[] { "DISPONIBLE", "NO_DISPONIBLE" });

        private async Task<Aeronave?> BuscarAsync(string? id) =>
            AerolineaMongoContext.IdValido(id) ? await _context.Aeronaves.Find(a => a.Id == id).FirstOrDefaultAsync() : null;
    }
}
