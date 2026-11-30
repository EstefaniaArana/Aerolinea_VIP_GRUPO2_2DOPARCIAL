using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // CRUD de rutas con sus FRECUENCIAS embebidas (RF-042). Las frecuencias se editan en el mismo formulario.
    [Authorize(Roles = RolesSistema.Admins)]
    public class RutaController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public RutaController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // GET: Ruta
        public async Task<IActionResult> Index()
        {
            return View(await _context.Rutas.Find(FilterDefinition<Ruta>.Empty).SortBy(r => r.IdSql).ToListAsync());
        }

        // GET: Ruta/Details/5
        public async Task<IActionResult> Details(string? id)
        {
            var ruta = await BuscarAsync(id);
            return ruta == null ? NotFound() : View(ruta);
        }

        // GET: Ruta/Create
        public async Task<IActionResult> Create()
        {
            await CargarListasAsync();
            var ruta = new Ruta { TarifaReferencial = 450 };
            ruta.Frecuencias.Add(new FrecuenciaRuta { DiaSemana = 1, HoraSalida = "09:00", HoraLlegada = "10:00" });
            return View(ruta);
        }

        // POST: Ruta/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Origen,Destino,TarifaReferencial,Activa,Frecuencias")] Ruta ruta, bool agregarFila = false)
        {
            if (agregarFila)
                return await RedibujarAsync(ruta, true);

            await CompletarAsync(ruta);
            if (!ModelState.IsValid) return await RedibujarAsync(ruta, false);

            ruta.IdSql = await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Rutas);
            await NumerarFrecuenciasAsync(ruta);
            await _context.Rutas.InsertOneAsync(ruta);
            TempData["Ok"] = "Ruta creada.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Ruta/Edit/5
        public async Task<IActionResult> Edit(string? id)
        {
            var ruta = await BuscarAsync(id);
            if (ruta == null) return NotFound();
            await CargarListasAsync();
            return View(ruta);
        }

        // POST: Ruta/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("Id,IdSql,Origen,Destino,TarifaReferencial,Activa,Frecuencias")] Ruta ruta, bool agregarFila = false)
        {
            if (id != ruta.Id) return NotFound();
            if (agregarFila)
                return await RedibujarAsync(ruta, true);

            await CompletarAsync(ruta);
            if (!ModelState.IsValid) return await RedibujarAsync(ruta, false);

            await NumerarFrecuenciasAsync(ruta);
            await _context.Rutas.ReplaceOneAsync(r => r.Id == id, ruta);
            // La tarifa va copiada en los vuelos futuros de la ruta
            await _context.Vuelos.UpdateManyAsync(v => v.Ruta.RutaId == id && v.FechaOperacion >= Reloj.Hoy,
                Builders<Vuelo>.Update.Set(v => v.Ruta.TarifaReferencial, ruta.TarifaReferencial));
            TempData["Ok"] = "Ruta actualizada.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Ruta/Delete/5
        public async Task<IActionResult> Delete(string? id)
        {
            var ruta = await BuscarAsync(id);
            return ruta == null ? NotFound() : View(ruta);
        }

        // POST: Ruta/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (await _context.Vuelos.CountDocumentsAsync(v => v.Ruta.RutaId == id) > 0)
            {
                TempData["Error"] = "No se puede eliminar: la ruta tiene vuelos. Puede desactivarla.";
                return RedirectToAction(nameof(Index));
            }
            await _context.Rutas.DeleteOneAsync(r => r.Id == id);
            TempData["Ok"] = "Ruta eliminada.";
            return RedirectToAction(nameof(Index));
        }

        // ---------- Ayudas ----------

        // Copia los datos del aeropuerto elegido (embebido) y quita filas de frecuencia vacías
        private async Task CompletarAsync(Ruta ruta)
        {
            ruta.Frecuencias = ruta.Frecuencias.Where(f => f.DiaSemana > 0 && !string.IsNullOrWhiteSpace(f.HoraSalida)).ToList();
            var origen = AerolineaMongoContext.IdValido(ruta.Origen.AeropuertoId) ? await _context.Aeropuertos.Find(a => a.Id == ruta.Origen.AeropuertoId).FirstOrDefaultAsync() : null;
            var destino = AerolineaMongoContext.IdValido(ruta.Destino.AeropuertoId) ? await _context.Aeropuertos.Find(a => a.Id == ruta.Destino.AeropuertoId).FirstOrDefaultAsync() : null;
            if (origen == null) ModelState.AddModelError("Origen.AeropuertoId", "Seleccione el origen.");
            else ruta.Origen = origen.ComoResumen();
            if (destino == null) ModelState.AddModelError("Destino.AeropuertoId", "Seleccione el destino.");
            else ruta.Destino = destino.ComoResumen();
            if (ruta.Frecuencias.Count == 0)
                ModelState.AddModelError("", "Registre al menos una frecuencia (día y horario).");
            ruta.Normalizar();
            // Las validaciones de IValidatableObject se ejecutan otra vez con los datos completos
            ModelState.Remove("Origen.CodigoIATA"); ModelState.Remove("Destino.CodigoIATA");
        }

        // Las frecuencias nuevas reciben un idSql único (se usa en los vuelos)
        private async Task NumerarFrecuenciasAsync(Ruta ruta)
        {
            var rutas = await _context.Rutas.Find(FilterDefinition<Ruta>.Empty).ToListAsync();
            int siguiente = rutas.SelectMany(r => r.Frecuencias).Select(f => f.IdSql).DefaultIfEmpty(0).Max() + 1;
            foreach (var f in ruta.Frecuencias.Where(f => f.IdSql == 0))
                f.IdSql = siguiente++;
        }

        private async Task<IActionResult> RedibujarAsync(Ruta ruta, bool agregarFila)
        {
            if (agregarFila)
            {
                ModelState.Clear();
                ruta.Frecuencias.Add(new FrecuenciaRuta { DiaSemana = 1, HoraSalida = "09:00", HoraLlegada = "10:00" });
            }
            await CargarListasAsync();
            return View(ruta);
        }

        private async Task CargarListasAsync()
        {
            var aeropuertos = await _context.Aeropuertos.Find(a => a.Activo).SortBy(a => a.Localidad).ToListAsync();
            ViewBag.Aeropuertos = new SelectList(aeropuertos, "Id", "Texto");
            ViewBag.Dias = new SelectList(Enumerable.Range(1, 7).Select(d => new { Valor = d, Texto = Ruta.Dias[d] }), "Valor", "Texto");
        }

        private async Task<Ruta?> BuscarAsync(string? id) =>
            AerolineaMongoContext.IdValido(id) ? await _context.Rutas.Find(r => r.Id == id).FirstOrDefaultAsync() : null;
    }
}
