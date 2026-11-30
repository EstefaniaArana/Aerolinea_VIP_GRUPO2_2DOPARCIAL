using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLA 20 (pasajeros) - MOD-04. Counter también puede consultar y actualizar datos permitidos.
    [Authorize(Roles = RolesSistema.Personal)]
    public class PasajeroController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public PasajeroController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // GET: Pasajero
        public async Task<IActionResult> Index(string? buscar)
        {
            var filtro = Builders<Pasajero>.Filter.Empty;
            if (!string.IsNullOrWhiteSpace(buscar))
            {
                var texto = new MongoDB.Bson.BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(buscar.Trim()), "i");
                filtro = Builders<Pasajero>.Filter.Regex(p => p.Apellidos, texto)
                       | Builders<Pasajero>.Filter.Regex(p => p.Nombres, texto)
                       | Builders<Pasajero>.Filter.Regex(p => p.NumeroDocumento, texto);
            }
            ViewBag.Buscar = buscar;
            return View(await _context.Pasajeros.Find(filtro).SortBy(p => p.Apellidos).ToListAsync());
        }

        // GET: Pasajero/Details/5  (con su historial de vuelos)
        public async Task<IActionResult> Details(string? id)
        {
            var pasajero = await BuscarAsync(id);
            if (pasajero == null) return NotFound();
            var asignaciones = await _context.Asignaciones.Find(a => a.PasajeroId == id).ToListAsync();
            var vuelos = (await _context.Vuelos.Find(Builders<Vuelo>.Filter.In(v => v.Id, asignaciones.Select(a => a.VueloId).Distinct())).ToListAsync())
                .ToDictionary(v => v.Id!);
            pasajero.CalcularViajes(asignaciones, vuelos);
            return View(pasajero);
        }

        // GET: Pasajero/Create
        public async Task<IActionResult> Create()
        {
            await CargarTiposAsync();
            return View(new Pasajero());
        }

        // POST: Pasajero/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("TipoDocumento,NumeroDocumento,Nombres,Apellidos,FechaNacimiento,Correo,Telefono")] Pasajero pasajero)
        {
            pasajero.Normalizar(await _context.DescripcionesAsync("TipoDocumentoIdentidad"));
            await ValidarDuplicadoAsync(pasajero);
            if (!ModelState.IsValid) { await CargarTiposAsync(); return View(pasajero); }

            pasajero.IdSql = await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Pasajeros);
            pasajero.FechaRegistro = Reloj.Ahora;
            await _context.Pasajeros.InsertOneAsync(pasajero);
            TempData["Ok"] = "Pasajero registrado.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Pasajero/Edit/5
        public async Task<IActionResult> Edit(string? id)
        {
            var pasajero = await BuscarAsync(id);
            if (pasajero == null) return NotFound();
            await CargarTiposAsync();
            return View(pasajero);
        }

        // POST: Pasajero/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("Id,IdSql,TipoDocumento,NumeroDocumento,Nombres,Apellidos,FechaNacimiento,Correo,Telefono,FechaRegistro")] Pasajero pasajero)
        {
            if (id != pasajero.Id) return NotFound();
            pasajero.FechaRegistro = Reloj.Normalizar(pasajero.FechaRegistro);
            pasajero.Normalizar(await _context.DescripcionesAsync("TipoDocumentoIdentidad"));
            await ValidarDuplicadoAsync(pasajero);
            if (!ModelState.IsValid) { await CargarTiposAsync(); return View(pasajero); }

            await _context.Pasajeros.ReplaceOneAsync(p => p.Id == id, pasajero);
            TempData["Ok"] = "Datos del pasajero actualizados.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Pasajero/Delete/5
        [Authorize(Roles = RolesSistema.Admins)]
        public async Task<IActionResult> Delete(string? id)
        {
            var pasajero = await BuscarAsync(id);
            return pasajero == null ? NotFound() : View(pasajero);
        }

        // POST: Pasajero/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesSistema.Admins)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (await _context.Asignaciones.CountDocumentsAsync(a => a.PasajeroId == id) > 0)
            {
                TempData["Error"] = "No se puede eliminar: el pasajero tiene vuelos asignados.";
                return RedirectToAction(nameof(Index));
            }
            await _context.Pasajeros.DeleteOneAsync(p => p.Id == id);
            TempData["Ok"] = "Pasajero eliminado.";
            return RedirectToAction(nameof(Index));
        }

        private async Task ValidarDuplicadoAsync(Pasajero p)
        {
            if (await _context.Pasajeros.CountDocumentsAsync(x => x.TipoDocumento.Codigo == p.TipoDocumento.Codigo && x.NumeroDocumento == p.NumeroDocumento && x.Id != p.Id) > 0)
                ModelState.AddModelError("NumeroDocumento", "Ya existe un pasajero con ese documento.");
        }

        private async Task CargarTiposAsync() =>
            ViewBag.Tipos = new SelectList(await _context.CatalogoAsync("TipoDocumentoIdentidad"), "Codigo", "Descripcion");

        private async Task<Pasajero?> BuscarAsync(string? id) =>
            AerolineaMongoContext.IdValido(id) ? await _context.Pasajeros.Find(p => p.Id == id).FirstOrDefaultAsync() : null;
    }
}
