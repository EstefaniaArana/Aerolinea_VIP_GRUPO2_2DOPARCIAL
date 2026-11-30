using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // CRUD de aeropuertos (colección "aeropuertos"), estilo scaffolding, asíncrono
    [Authorize(Roles = RolesSistema.Admins)]
    public class AeropuertoController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public AeropuertoController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // GET: Aeropuerto
        public async Task<IActionResult> Index()
        {
            return View(await _context.Aeropuertos.Find(FilterDefinition<Aeropuerto>.Empty).SortBy(a => a.IdSql).ToListAsync());
        }

        // GET: Aeropuerto/Details/5
        public async Task<IActionResult> Details(string? id)
        {
            var aeropuerto = await BuscarAsync(id);
            return aeropuerto == null ? NotFound() : View(aeropuerto);
        }

        // GET: Aeropuerto/Create
        public IActionResult Create() => View(new Aeropuerto());

        // POST: Aeropuerto/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("CodigoIATA,Nombre,Localidad,Activo")] Aeropuerto aeropuerto)
        {
            aeropuerto.Normalizar();
            if (await _context.Aeropuertos.CountDocumentsAsync(a => a.CodigoIATA == aeropuerto.CodigoIATA) > 0)
                ModelState.AddModelError("CodigoIATA", "Ya existe un aeropuerto con ese código.");
            if (!ModelState.IsValid) return View(aeropuerto);

            aeropuerto.IdSql = await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Aeropuertos);
            await _context.Aeropuertos.InsertOneAsync(aeropuerto);
            TempData["Ok"] = "Aeropuerto creado.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Aeropuerto/Edit/5
        public async Task<IActionResult> Edit(string? id)
        {
            var aeropuerto = await BuscarAsync(id);
            return aeropuerto == null ? NotFound() : View(aeropuerto);
        }

        // POST: Aeropuerto/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("Id,IdSql,CodigoIATA,Nombre,Localidad,Activo")] Aeropuerto aeropuerto)
        {
            if (id != aeropuerto.Id) return NotFound();
            aeropuerto.Normalizar();
            if (await _context.Aeropuertos.CountDocumentsAsync(a => a.CodigoIATA == aeropuerto.CodigoIATA && a.Id != id) > 0)
                ModelState.AddModelError("CodigoIATA", "Ya existe un aeropuerto con ese código.");
            if (!ModelState.IsValid) return View(aeropuerto);

            await _context.Aeropuertos.ReplaceOneAsync(a => a.Id == id, aeropuerto);

            // Los datos van copiados (embebidos) en rutas y vuelos: se actualizan esas copias
            var resumen = aeropuerto.ComoResumen();
            await _context.Rutas.UpdateManyAsync(r => r.Origen.AeropuertoId == id, Builders<Ruta>.Update.Set(r => r.Origen, resumen));
            await _context.Rutas.UpdateManyAsync(r => r.Destino.AeropuertoId == id, Builders<Ruta>.Update.Set(r => r.Destino, resumen));
            await _context.Vuelos.UpdateManyAsync(v => v.Ruta.Origen.AeropuertoId == id, Builders<Vuelo>.Update.Set(v => v.Ruta.Origen, resumen));
            await _context.Vuelos.UpdateManyAsync(v => v.Ruta.Destino.AeropuertoId == id, Builders<Vuelo>.Update.Set(v => v.Ruta.Destino, resumen));

            TempData["Ok"] = "Aeropuerto actualizado.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Aeropuerto/Delete/5
        public async Task<IActionResult> Delete(string? id)
        {
            var aeropuerto = await BuscarAsync(id);
            return aeropuerto == null ? NotFound() : View(aeropuerto);
        }

        // POST: Aeropuerto/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            // Integridad referencial (RF-048): no se elimina si una ruta lo usa
            if (await _context.Rutas.CountDocumentsAsync(r => r.Origen.AeropuertoId == id || r.Destino.AeropuertoId == id) > 0)
            {
                TempData["Error"] = "No se puede eliminar: hay rutas que usan este aeropuerto. Puede desactivarlo.";
                return RedirectToAction(nameof(Index));
            }
            await _context.Aeropuertos.DeleteOneAsync(a => a.Id == id);
            TempData["Ok"] = "Aeropuerto eliminado.";
            return RedirectToAction(nameof(Index));
        }

        private async Task<Aeropuerto?> BuscarAsync(string? id) =>
            AerolineaMongoContext.IdValido(id) ? await _context.Aeropuertos.Find(a => a.Id == id).FirstOrDefaultAsync() : null;
    }
}
