using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLA 18: administración de vuelos (RF-040). Incluye "Crear programación" automática.
    // Las reglas RT-01, RT-02 y RT-03 están en Models/Vuelo_Calculos.cs (ValidarProgramacion).
    [Authorize(Roles = RolesSistema.Admins)]
    public class VueloController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public VueloController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // GET: Vuelo
        public async Task<IActionResult> Index(DateTime? desde, DateTime? hasta, string? estado)
        {
            var inicio = Reloj.Normalizar((desde ?? DateTime.Today.AddDays(-60)).Date);
            var fin = Reloj.Normalizar((hasta ?? DateTime.Today.AddDays(60)).Date);
            var filtro = Builders<Vuelo>.Filter.Gte(v => v.FechaOperacion, inicio) & Builders<Vuelo>.Filter.Lte(v => v.FechaOperacion, fin);
            if (!string.IsNullOrEmpty(estado))
                filtro &= Builders<Vuelo>.Filter.Eq(v => v.Estado, estado);

            ViewBag.Desde = inicio.ToString("yyyy-MM-dd");
            ViewBag.Hasta = fin.ToString("yyyy-MM-dd");
            ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoVuelo"), "Codigo", "Descripcion", estado);
            ViewBag.Lunes = DateTime.Today.AddDays((8 - (int)DateTime.Today.DayOfWeek) % 7 == 0 ? 7 : (8 - (int)DateTime.Today.DayOfWeek) % 7).ToString("yyyy-MM-dd");
            return View(await _context.VuelosConOcupacionAsync(filtro));
        }

        // GET: Vuelo/Details/5
        public async Task<IActionResult> Details(string? id)
        {
            var vuelo = await BuscarAsync(id);
            if (vuelo == null) return NotFound();
            Aeronave? aeronave = vuelo.Aeronave == null ? null : await _context.Aeronaves.Find(a => a.Id == vuelo.Aeronave.AeronaveId).FirstOrDefaultAsync();
            vuelo.CalcularAsientos(aeronave, await _context.AsignacionesQueOcupanAsync(new[] { vuelo.Id! }), await _context.EstadosVisualesAsync());
            return View(vuelo);
        }

        // GET: Vuelo/Create
        public async Task<IActionResult> Create()
        {
            await CargarListasAsync(null, null, null);
            return View(new Vuelo { FechaOperacion = DateTime.Today.AddDays(1) });
        }

        // POST: Vuelo/Create  (la frecuencia define la ruta; la aeronave es opcional)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("FechaOperacion,Estado")] Vuelo vuelo, int frecuenciaIdSql, string? aeronaveId)
        {
            var errores = await ArmarYValidarAsync(vuelo, frecuenciaIdSql, aeronaveId);
            errores.ForEach(e => ModelState.AddModelError("", e));
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(frecuenciaIdSql, aeronaveId, vuelo.Estado);
                return View(vuelo);
            }
            vuelo.IdSql = await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Vuelos);
            await _context.Vuelos.InsertOneAsync(vuelo);
            TempData["Ok"] = "Vuelo " + vuelo.Codigo + " programado.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Vuelo/Edit/5
        public async Task<IActionResult> Edit(string? id)
        {
            var vuelo = await BuscarAsync(id);
            if (vuelo == null) return NotFound();
            await CargarListasAsync(vuelo.Frecuencia.IdSql, vuelo.Aeronave?.AeronaveId, vuelo.Estado);
            return View(vuelo);
        }

        // POST: Vuelo/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("Id,IdSql,FechaOperacion,Estado")] Vuelo vuelo, int frecuenciaIdSql, string? aeronaveId)
        {
            if (id != vuelo.Id) return NotFound();
            var errores = await ArmarYValidarAsync(vuelo, frecuenciaIdSql, aeronaveId);

            // Con pasajeros asignados no se cambia la fecha ni se quita la aeronave
            var actual = await BuscarAsync(id);
            long ocupados = await _context.Asignaciones.CountDocumentsAsync(a => a.VueloId == id && (a.Estado == "PENDIENTE" || a.Estado == "CONFIRMADA"));
            if (actual != null && ocupados > 0 && (actual.FechaOperacion.Date != vuelo.FechaOperacion.Date || vuelo.Aeronave == null))
                errores.Add("El vuelo tiene " + ocupados + " asiento(s) vendidos: no se puede cambiar la fecha ni quitar la aeronave.");

            errores.ForEach(e => ModelState.AddModelError("", e));
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(frecuenciaIdSql, aeronaveId, vuelo.Estado);
                return View(vuelo);
            }
            await _context.Vuelos.ReplaceOneAsync(v => v.Id == id, vuelo);
            TempData["Ok"] = "Vuelo actualizado.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Vuelo/Delete/5
        public async Task<IActionResult> Delete(string? id)
        {
            var vuelo = await BuscarAsync(id);
            return vuelo == null ? NotFound() : View(vuelo);
        }

        // POST: Vuelo/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (await _context.Asignaciones.CountDocumentsAsync(a => a.VueloId == id) > 0
                || await _context.Itinerarios.CountDocumentsAsync(i => i.Tramos.Any(t => t.VueloId == id)) > 0)
            {
                TempData["Error"] = "No se puede eliminar: el vuelo tiene reservas o pertenece a un itinerario. Puede cancelarlo (Editar > Estado).";
                return RedirectToAction(nameof(Index));
            }
            await _context.Vuelos.DeleteOneAsync(v => v.Id == id);
            TempData["Ok"] = "Vuelo eliminado.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Vuelo/Generar  "Crear programación": genera los vuelos de 7 días desde una fecha
        // según las frecuencias activas, con la aeronave que usó la frecuencia la última vez.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Generar(DateTime desde)
        {
            var rutas = await _context.Rutas.Find(r => r.Activa).ToListAsync();
            var aeronaves = (await _context.Aeronaves.Find(FilterDefinition<Aeronave>.Empty).ToListAsync()).ToDictionary(a => a.Id!);
            int creados = 0, omitidos = 0;
            int idSql = await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Vuelos);

            for (int d = 0; d < 7; d++)
            {
                var fecha = Reloj.Normalizar(desde.Date.AddDays(d));
                int dia = Vuelo.DiaSemanaDe(fecha);
                var delDia = await _context.Vuelos.Find(v => v.FechaOperacion == fecha).ToListAsync();

                foreach (var ruta in rutas)
                    foreach (var f in ruta.Frecuencias.Where(f => f.Activa && f.DiaSemana == dia))
                    {
                        var anterior = await _context.Vuelos.Find(v => v.Frecuencia.IdSql == f.IdSql && v.Aeronave != null)
                            .SortByDescending(v => v.FechaOperacion).FirstOrDefaultAsync();
                        var aeronave = anterior?.Aeronave != null ? aeronaves.GetValueOrDefault(anterior.Aeronave.AeronaveId) : null;

                        var vuelo = new Vuelo { FechaOperacion = fecha, Estado = "PROGRAMADO" };
                        Completar(vuelo, ruta, f, aeronave);
                        var errores = vuelo.ValidarProgramacion(ruta, aeronave, delDia);
                        if (errores.Count > 0) { omitidos++; continue; }

                        vuelo.IdSql = idSql++;
                        await _context.Vuelos.InsertOneAsync(vuelo);
                        delDia.Add(vuelo);
                        creados++;
                    }
            }
            TempData["Ok"] = "Programación generada: " + creados + " vuelo(s) nuevos, " + omitidos + " omitido(s) por existir o por conflicto.";
            return RedirectToAction(nameof(Index), new { desde = desde.ToString("yyyy-MM-dd"), hasta = desde.AddDays(7).ToString("yyyy-MM-dd") });
        }

        // ---------- Ayudas ----------

        // Embebe ruta, frecuencia y aeronave en el vuelo y aplica las reglas de negocio
        private async Task<List<string>> ArmarYValidarAsync(Vuelo vuelo, int frecuenciaIdSql, string? aeronaveId)
        {
            var errores = new List<string>();
            vuelo.Normalizar();
            var ruta = await _context.Rutas.Find(r => r.Frecuencias.Any(f => f.IdSql == frecuenciaIdSql)).FirstOrDefaultAsync();
            if (ruta == null)
            {
                errores.Add("Seleccione una frecuencia válida.");
                return errores;
            }
            Aeronave? aeronave = null;
            if (!string.IsNullOrEmpty(aeronaveId))
            {
                aeronave = AerolineaMongoContext.IdValido(aeronaveId) ? await _context.Aeronaves.Find(a => a.Id == aeronaveId).FirstOrDefaultAsync() : null;
                if (aeronave == null) errores.Add("La aeronave no existe (RF-048).");
            }
            Completar(vuelo, ruta, ruta.Frecuencias.First(f => f.IdSql == frecuenciaIdSql), aeronave);

            var mismoDia = await _context.Vuelos.Find(v => v.FechaOperacion == vuelo.FechaOperacion).ToListAsync();
            errores.AddRange(vuelo.ValidarProgramacion(ruta, aeronave, mismoDia));
            return errores;
        }

        private static void Completar(Vuelo vuelo, Ruta ruta, FrecuenciaRuta f, Aeronave? aeronave)
        {
            vuelo.Ruta = new RutaVuelo { RutaId = ruta.Id!, TarifaReferencial = ruta.TarifaReferencial, Origen = ruta.Origen, Destino = ruta.Destino };
            vuelo.Frecuencia = new FrecuenciaVuelo { IdSql = f.IdSql, DiaSemana = f.DiaSemana, HoraSalida = f.HoraSalida, HoraLlegada = f.HoraLlegada };
            vuelo.Aeronave = aeronave?.ComoResumen();
        }

        private async Task CargarListasAsync(int? frecuencia, string? aeronaveId, string? estado)
        {
            var rutas = await _context.Rutas.Find(r => r.Activa).SortBy(r => r.IdSql).ToListAsync();
            var frecuencias = rutas.SelectMany(r => r.Frecuencias.Where(f => f.Activa)
                .Select(f => new { f.IdSql, Texto = r.Texto + " · " + Ruta.TextoFrecuencia(f) })).ToList();
            ViewBag.Frecuencias = new SelectList(frecuencias, "IdSql", "Texto", frecuencia);
            var aeronaves = await _context.Aeronaves.Find(FilterDefinition<Aeronave>.Empty).SortBy(a => a.Matricula).ToListAsync();
            ViewBag.Aeronaves = new SelectList(aeronaves.Select(a => new { a.Id, Texto = a.Texto + " (" + a.Estado + ")" }), "Id", "Texto", aeronaveId);
            ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoVuelo"), "Codigo", "Descripcion", estado ?? "PROGRAMADO");
        }

        private async Task<Vuelo?> BuscarAsync(string? id) =>
            AerolineaMongoContext.IdValido(id) ? await _context.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync() : null;
    }
}
