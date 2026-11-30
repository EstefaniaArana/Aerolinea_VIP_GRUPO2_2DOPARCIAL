using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLAS 5, 6 y 7: búsqueda, resultados y disponibilidad. Es PÚBLICO (sin [Authorize]).
    public class VuelosController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public VuelosController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // ---------- PANTALLA 5: BUSCAR ----------  @model List<Ruta> (tabla de días de operación)
        public async Task<IActionResult> Buscar(string? origen, string? destino, DateTime? fecha, int? pasajeros)
        {
            await CargarOrigenesAsync(origen);
            ViewBag.Destino = destino ?? "";
            ViewBag.Fecha = fecha?.ToString("yyyy-MM-dd") ?? "";
            ViewBag.Pasajeros = pasajeros ?? 1;
            var rutas = await _context.Rutas.Find(r => r.Activa).SortBy(r => r.IdSql).ToListAsync();
            return View(rutas);
        }

        // DESTINOS (JSON): lo llama jQuery (wwwroot/js/busqueda.js) cuando cambia el origen
        public async Task<IActionResult> Destinos(string? origen)
        {
            var aeropuertos = await _context.Aeropuertos.Find(a => a.Activo).ToListAsync();
            var ap = aeropuertos.FirstOrDefault(a => a.CodigoIATA == origen);
            if (ap == null)
                return Json(new List<object>());

            var rutas = await _context.Rutas.Find(r => r.Activa).ToListAsync();
            var ids = Ruta.DestinosAlcanzables(rutas, ap.Id!);
            var lista = aeropuertos.Where(a => ids.Contains(a.Id!)).OrderBy(a => a.Localidad)
                .Select(a => new { codigo = a.CodigoIATA, texto = a.Texto }).ToList();
            return Json(lista);
        }

        // ---------- PANTALLA 6: RESULTADOS ----------  @model List<Vuelo> (si hay escala, el vuelo trae su Conexion)
        public async Task<IActionResult> Resultados(string? origen, string? destino, DateTime? fecha, int? pasajeros, string? horario)
        {
            await _context.LiberarReservasVencidasAsync();
            var aeropuertos = await _context.Aeropuertos.Find(a => a.Activo).ToListAsync();
            var rutas = await _context.Rutas.Find(r => r.Activa).ToListAsync();

            // 1) RF-051: el servidor repite TODAS las validaciones
            var apOrigen = aeropuertos.FirstOrDefault(a => a.CodigoIATA == origen);
            var apDestino = aeropuertos.FirstOrDefault(a => a.CodigoIATA == destino);
            string? error = null;
            if (apOrigen == null || apDestino == null) error = "Seleccione un origen y un destino válidos.";
            else if (apOrigen.Id == apDestino.Id) error = "El origen y el destino deben ser distintos.";
            else if (fecha == null) error = "Indique la fecha de salida.";
            else if (fecha.Value.Date < DateTime.Today) error = "La fecha no puede ser anterior a hoy.";
            else if (pasajeros == null || pasajeros < 1 || pasajeros > Aeronave.CapacidadMaxima) error = "La cantidad de pasajeros debe estar entre 1 y 7.";
            else if (!Ruta.DestinosAlcanzables(rutas, apOrigen.Id!).Contains(apDestino.Id!)) error = "No existe una ruta entre el origen y el destino seleccionados.";

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Buscar), new { origen, destino, fecha = fecha?.ToString("yyyy-MM-dd"), pasajeros });
            }

            // 2) Vuelos de ese día con su ocupación
            var dia = Reloj.Normalizar(fecha!.Value.Date);
            var vuelosDia = await _context.VuelosConOcupacionAsync(Builders<Vuelo>.Filter.Eq(v => v.FechaOperacion, dia));
            var opciones = new List<Vuelo>();

            bool hayDirecta = rutas.Any(r => r.Origen.AeropuertoId == apOrigen!.Id && r.Destino.AeropuertoId == apDestino!.Id);
            if (hayDirecta)
            {
                opciones = vuelosDia.Where(v => v.Ruta.Origen.AeropuertoId == apOrigen!.Id && v.Ruta.Destino.AeropuertoId == apDestino!.Id)
                                    .OrderBy(v => v.Salida).ToList();
            }
            else
            {
                // Con una escala (ej. Quito -> Guayaquil -> Galápagos)
                foreach (var t1 in vuelosDia.Where(v => v.Ruta.Origen.AeropuertoId == apOrigen!.Id && v.Estado != "CANCELADO"))
                {
                    var t2 = vuelosDia.Where(v => v.Ruta.Destino.AeropuertoId == apDestino!.Id && v.Estado != "CANCELADO" && t1.ConectaCon(v))
                                      .OrderBy(v => v.Salida).FirstOrDefault();
                    if (t2 != null)
                    {
                        t1.AsignarConexion(t2);
                        opciones.Add(t1);
                    }
                }
            }

            // 3) Filtro opcional por franja horaria
            if (!string.IsNullOrEmpty(horario))
                opciones = opciones.Where(o => o.Franja == horario).ToList();

            // 4) Sin resultados: se informa qué días opera la ruta (RF-011)
            if (opciones.Count == 0)
            {
                var directa = rutas.FirstOrDefault(r => r.Origen.AeropuertoId == apOrigen!.Id && r.Destino.AeropuertoId == apDestino!.Id);
                ViewBag.Info = directa != null
                    ? "No hay vuelos ese día. La ruta " + directa.TextoLargo + " opera: " + directa.DiasTexto + "."
                    : "No hay vuelos con conexión para esa fecha.";
            }

            ViewBag.Resumen = apOrigen!.Localidad + " → " + apDestino!.Localidad + " · " + dia.ToString("dd/MM/yyyy") + " · " + pasajeros + " pasajero(s)";
            ViewBag.Origen = origen;
            ViewBag.Destino = destino;
            ViewBag.Fecha = dia.ToString("yyyy-MM-dd");
            ViewBag.Pasajeros = pasajeros;
            ViewBag.Horarios = new SelectList(new[] { "Mañana", "Tarde", "Noche" }, horario);
            ViewBag.Ahora = Reloj.Ahora;
            return View(opciones);
        }

        // ---------- PANTALLA 7: DISPONIBILIDAD (MAPA DE ASIENTOS) ----------  @model Vuelo
        public async Task<IActionResult> Disponibilidad(string? id, int? pasajeros)
        {
            if (!AerolineaMongoContext.IdValido(id))
                return NotFound();

            await _context.LiberarReservasVencidasAsync();
            var vuelo = await _context.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
            if (vuelo == null)
                return NotFound();

            Aeronave? aeronave = null;
            if (vuelo.Aeronave != null)
                aeronave = await _context.Aeronaves.Find(a => a.Id == vuelo.Aeronave.AeronaveId).FirstOrDefaultAsync();

            var asignaciones = await _context.AsignacionesQueOcupanAsync(new[] { vuelo.Id! });
            vuelo.CalcularAsientos(aeronave, asignaciones, await _context.EstadosVisualesAsync());

            ViewBag.Pasajeros = pasajeros ?? 1;
            ViewBag.Motivo = vuelo.MotivoNoVendible(pasajeros ?? 1, Reloj.Ahora);
            ViewBag.Corte = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
            return View(vuelo);
        }

        private async Task CargarOrigenesAsync(string? origen)
        {
            var aeropuertos = await _context.Aeropuertos.Find(a => a.Activo).SortBy(a => a.Localidad).ToListAsync();
            ViewBag.Origenes = new SelectList(aeropuertos, "CodigoIATA", "Texto", string.IsNullOrEmpty(origen) ? "UIO" : origen);
            ViewBag.Hoy = DateTime.Today.ToString("yyyy-MM-dd");
        }
    }
}
