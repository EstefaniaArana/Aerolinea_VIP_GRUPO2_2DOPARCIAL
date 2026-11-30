using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // RESERVAS DEL CLIENTE (pantallas 8, 9, 10, 13 y 14).
    // Flujo: SeleccionAsiento -> DatosPasajeros -> Resumen -> Confirmar -> Compras/Pagar
    // Mientras se arma, la selección se guarda en la SESIÓN (no en una clase ViewModel).
    [Authorize]
    public class ReservasController : Controller
    {
        private const string ClaveSeleccion = "Reserva.Seleccion";   // List<Asignacion>
        private const string ClavePasajeros = "Reserva.Pasajeros";   // List<Pasajero>
        private readonly AerolineaMongoContext _context;

        public ReservasController(AerolineaMongoContext context)
        {
            _context = context;
        }

        private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        private bool EsPersonal => User.IsInRole(RolesSistema.Superusuario) || User.IsInRole(RolesSistema.Administrador) || User.IsInRole(RolesSistema.Counter);

        // ---------- PANTALLA 8: SELECCIÓN DE VUELO Y ASIENTO ----------  @model List<Vuelo>
        public async Task<IActionResult> SeleccionAsiento(string? id, string? tramo2, int? pasajeros)
        {
            int cantidad = pasajeros ?? 1;
            var ids = new List<string?> { id, tramo2 }.Where(x => x != null).Select(x => x!).ToList();
            if (!AerolineaMongoContext.IdValido(id) || ids.Any(x => !AerolineaMongoContext.IdValido(x)) || cantidad < 1 || cantidad > Aeronave.CapacidadMaxima)
            {
                TempData["Error"] = "Seleccione un vuelo y entre 1 y 7 pasajeros.";
                return RedirectToAction("Buscar", "Vuelos");
            }

            await _context.LiberarReservasVencidasAsync();
            var (vuelos, error) = await CargarVuelosConMapaAsync(ids, cantidad);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Buscar", "Vuelos");
            }

            ViewBag.Cantidad = cantidad;
            return View(vuelos);
        }

        // ---------- PANTALLA 9: DATOS DE LOS PASAJEROS ----------  @model List<Pasajero>
        // asientos llega como "vueloId|numero" desde los checkbox del mapa
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DatosPasajeros(List<string> vuelos, int cantidad, List<string> asientos)
        {
            var (lista, error) = await CargarVuelosConMapaAsync(vuelos, cantidad);
            if (error == null)
            {
                // Cada vuelo debe tener exactamente "cantidad" asientos libres elegidos
                var seleccion = new List<Asignacion>();
                foreach (var v in lista)
                {
                    var elegidos = asientos.Where(a => a.StartsWith(v.Id + "|"))
                        .Select(a => int.TryParse(a.Split('|')[1], out var n) ? n : 0).Distinct().ToList();
                    if (elegidos.Count != cantidad)
                        error = "Elija " + cantidad + " asiento(s) en el vuelo " + v.RutaTexto + ".";
                    else if (elegidos.Any(n => !v.Asientos.Any(s => s.NumeroAsiento == n && s.Libre)))
                        error = "Uno de los asientos elegidos ya no está disponible (RF-014).";
                    else
                        seleccion.AddRange(elegidos.Select(n => new Asignacion { VueloId = v.Id!, NumeroAsiento = n, ImporteTramo = v.Precio }));
                }
                if (error == null)
                {
                    await GuardarSesionAsync(ClaveSeleccion, seleccion);
                    await CargarTiposAsync();
                    var pasajeros = await LeerSesionAsync<List<Pasajero>>(ClavePasajeros) ?? new List<Pasajero>();
                    while (pasajeros.Count < cantidad) pasajeros.Add(new Pasajero());
                    return View(pasajeros.Take(cantidad).ToList());
                }
            }
            TempData["Error"] = error;
            return RedirectToAction(nameof(SeleccionAsiento), new { id = vuelos.FirstOrDefault(), tramo2 = vuelos.Skip(1).FirstOrDefault(), pasajeros = cantidad });
        }

        // ---------- PANTALLA 10: RESUMEN (todavía NO guarda) ----------  @model List<Asignacion>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resumen(List<Pasajero> pasajeros)
        {
            var seleccion = await LeerSesionAsync<List<Asignacion>>(ClaveSeleccion);
            if (seleccion == null || seleccion.Count == 0)
            {
                TempData["Error"] = "La selección de asientos expiró. Vuelva a buscar el vuelo.";
                return RedirectToAction("Buscar", "Vuelos");
            }

            // RF-017: el mismo pasajero no puede ocupar dos asientos del mismo vuelo
            if (pasajeros.GroupBy(p => p.ClaveDocumento).Any(g => g.Count() > 1))
                ModelState.AddModelError("", "Hay pasajeros repetidos (mismo documento).");

            int cantidad = seleccion.Count / seleccion.Select(s => s.VueloId).Distinct().Count();
            if (pasajeros.Count != cantidad)
                ModelState.AddModelError("", "Debe registrar " + cantidad + " pasajero(s).");

            // RF-024 / RF-051: validación del servidor (Data Annotations + IValidatableObject)
            if (!ModelState.IsValid)
            {
                await CargarTiposAsync();
                return View(nameof(DatosPasajeros), pasajeros);
            }

            await GuardarSesionAsync(ClavePasajeros, pasajeros);
            return View(await ArmarResumenAsync(seleccion, pasajeros));
        }

        // ---------- CONFIRMAR: guarda la reserva PENDIENTE ----------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirmar(string? accion, bool acepta)
        {
            var seleccion = await LeerSesionAsync<List<Asignacion>>(ClaveSeleccion);
            var pasajeros = await LeerSesionAsync<List<Pasajero>>(ClavePasajeros);
            if (seleccion == null || pasajeros == null || pasajeros.Count == 0)
            {
                TempData["Error"] = "La selección expiró. Vuelva a buscar el vuelo.";
                return RedirectToAction("Buscar", "Vuelos");
            }
            if (!acepta)
            {
                ViewBag.Error = "Debe aceptar las condiciones de la reserva.";
                return View(nameof(Resumen), await ArmarResumenAsync(seleccion, pasajeros));
            }

            // 1) Verificación doble: la disponibilidad se revisa otra vez justo antes de guardar
            var vueloIds = seleccion.Select(s => s.VueloId).Distinct().ToList();
            var (_, error) = await CargarVuelosConMapaAsync(vueloIds, pasajeros.Count);
            var ocupadas = await _context.AsignacionesQueOcupanAsync(vueloIds);
            if (error == null && seleccion.Any(s => ocupadas.Any(o => o.VueloId == s.VueloId && o.NumeroAsiento == s.NumeroAsiento)))
                error = "La disponibilidad cambió: uno de los asientos ya fue tomado. Elija otro (RF-050).";
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(SeleccionAsiento), new { id = vueloIds[0], tramo2 = vueloIds.Skip(1).FirstOrDefault(), pasajeros = pasajeros.Count });
            }

            var ahora = Reloj.Ahora;
            var tipos = await _context.DescripcionesAsync("TipoDocumentoIdentidad");
            var insertadas = new List<string>();
            Reserva? reserva = null;
            try
            {
                // 2) Pasajeros: si ya existe uno con el mismo documento se reutiliza
                var idsPasajeros = new List<string>();
                foreach (var p in pasajeros)
                {
                    p.Normalizar(tipos);
                    var existente = await _context.Pasajeros.Find(x => x.TipoDocumento.Codigo == p.TipoDocumento.Codigo && x.NumeroDocumento == p.NumeroDocumento).FirstOrDefaultAsync();
                    if (existente == null)
                    {
                        p.Id = null;
                        p.IdSql = await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Pasajeros);
                        p.FechaRegistro = ahora;
                        await _context.Pasajeros.InsertOneAsync(p);
                        existente = p;
                    }
                    idsPasajeros.Add(existente.Id!);
                }

                // 3) Reserva PENDIENTE (expira en 15 min si no se paga)
                reserva = Reserva.Nueva(await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Reservas), UsuarioId, ahora);
                await _context.Reservas.InsertOneAsync(reserva);

                // 4) Asignaciones: el pasajero 1 recibe el primer asiento de cada vuelo, el 2 el segundo...
                int idSql = await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Asignaciones);
                foreach (var vueloId in vueloIds)
                {
                    var asientosVuelo = seleccion.Where(s => s.VueloId == vueloId).OrderBy(s => s.NumeroAsiento).ToList();
                    for (int i = 0; i < asientosVuelo.Count; i++)
                    {
                        var a = Asignacion.Nueva(idSql++, reserva.Id!, idsPasajeros[i], vueloId, asientosVuelo[i].NumeroAsiento, asientosVuelo[i].ImporteTramo, ahora);
                        await _context.Asignaciones.InsertOneAsync(a);
                        insertadas.Add(a.Id!);
                    }
                }

                // 5) Control de concurrencia: si otra persona tomó el mismo asiento a la vez, se compensa
                var despues = await _context.AsignacionesQueOcupanAsync(vueloIds);
                bool choque = despues.GroupBy(a => new { a.VueloId, a.NumeroAsiento }).Any(g => g.Count() > 1 && g.Any(x => insertadas.Contains(x.Id!)));
                bool sobreventa = despues.GroupBy(a => a.VueloId).Any(g => g.Count() > Aeronave.CapacidadMaxima);
                if (choque || sobreventa)
                    throw new InvalidOperationException("ASIENTO_TOMADO");
            }
            catch (Exception ex)
            {
                // COMPENSACIÓN (RNF-012): se deshace lo insertado para no dejar estados parciales
                if (insertadas.Count > 0)
                    await _context.Asignaciones.DeleteManyAsync(Builders<Asignacion>.Filter.In(a => a.Id, insertadas));
                if (reserva?.Id != null)
                    await _context.Reservas.DeleteOneAsync(r => r.Id == reserva.Id);

                TempData["Error"] = ex.Message == "ASIENTO_TOMADO"
                    ? "Otro cliente tomó uno de los asientos al mismo tiempo. Elija otro asiento."
                    : "No se pudo guardar la reserva. Intente nuevamente.";
                return RedirectToAction(nameof(SeleccionAsiento), new { id = vueloIds[0], tramo2 = vueloIds.Skip(1).FirstOrDefault(), pasajeros = pasajeros.Count });
            }

            HttpContext.Session.Remove(ClaveSeleccion);
            HttpContext.Session.Remove(ClavePasajeros);
            await HttpContext.Session.CommitAsync();

            TempData["Ok"] = "Reserva " + reserva.CodigoReserva + " registrada (pendiente de pago hasta " + reserva.VenceTexto + ").";
            return accion == "pagar"
                ? RedirectToAction("Pagar", "Compras", new { id = reserva.Id })
                : RedirectToAction("Confirmacion", "Compras", new { id = reserva.Id });
        }

        // ---------- PANTALLA 13: MIS RESERVAS ----------  @model List<Reserva>
        public async Task<IActionResult> MisReservas(string? estado, DateTime? desde, DateTime? hasta)
        {
            await _context.LiberarReservasVencidasAsync();
            var filtro = Builders<Reserva>.Filter.Eq(r => r.UsuarioId, UsuarioId);     // RF-027: solo las propias
            if (!string.IsNullOrEmpty(estado))
                filtro &= Builders<Reserva>.Filter.Eq(r => r.Estado, estado);

            var reservas = await _context.EnlazarReservasAsync(await _context.Reservas.Find(filtro).SortByDescending(r => r.IdSql).ToListAsync());

            if (desde != null && hasta != null && hasta < desde)
                ViewBag.Error = "La fecha «Hasta» no puede ser anterior a «Desde».";
            else
            {
                if (desde != null) reservas = reservas.Where(r => r.FechaViaje >= desde.Value.Date).ToList();
                if (hasta != null) reservas = reservas.Where(r => r.FechaViaje <= hasta.Value.Date).ToList();
            }

            ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoReserva"), "Codigo", "Descripcion", estado);
            ViewBag.Desde = desde?.ToString("yyyy-MM-dd");
            ViewBag.Hasta = hasta?.ToString("yyyy-MM-dd");
            ViewBag.Ahora = Reloj.Ahora;
            return View(reservas);
        }

        // ---------- PANTALLA 14: GESTIÓN Y CANCELACIÓN ----------  @model Reserva
        public async Task<IActionResult> Gestionar(string? id)
        {
            var reserva = await _context.ReservaEnlazadaAsync(id);
            if (reserva == null)
                return NotFound();
            if (reserva.UsuarioId != UsuarioId && !EsPersonal)
                return Forbid();           // RF-033: no se ven reservas ajenas

            ViewBag.Motivo = reserva.MotivoNoCancelable(Reloj.Ahora);
            ViewBag.Ahora = Reloj.Ahora;
            return View(reserva);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancelar(string id, string? motivo)
        {
            var reserva = await _context.ReservaEnlazadaAsync(id);
            if (reserva == null)
                return NotFound();
            if (reserva.UsuarioId != UsuarioId && !EsPersonal)
                return Forbid();

            var ahora = Reloj.Ahora;
            string? error = reserva.MotivoNoCancelable(ahora);
            if (error == null && (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length < 10 || motivo.Length > 300))
                error = "El motivo debe tener entre 10 y 300 caracteres.";
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Gestionar), new { id });
            }

            // Transición aprobada: reserva CANCELADA, asientos liberados y compra anulada
            await _context.Reservas.UpdateOneAsync(r => r.Id == id, Builders<Reserva>.Update.Set(r => r.Estado, "CANCELADA"));
            await _context.Asignaciones.UpdateManyAsync(
                Builders<Asignacion>.Filter.Eq(a => a.ReservaId, id) & Builders<Asignacion>.Filter.In(a => a.Estado, Asignacion.EstadosQueOcupan),
                Builders<Asignacion>.Update.Set(a => a.Estado, "CANCELADA"));
            if (reserva.Compra != null && reserva.Compra.Estado != "ANULADA")
            {
                reserva.Compra.Anular(await _context.SiguienteIdSqlEmbebidoAsync("comprobantes"), ahora);
                await _context.Compras.ReplaceOneAsync(c => c.Id == reserva.Compra.Id, reserva.Compra);
            }

            TempData["Ok"] = "Reserva " + reserva.CodigoReserva + " cancelada. Los asientos quedaron libres.";
            return EsPersonal && reserva.UsuarioId != UsuarioId
                ? RedirectToAction("Details", "Reserva", new { id })
                : RedirectToAction(nameof(MisReservas));
        }

        // ---------- Ayudas ----------

        // Carga los vuelos con su mapa de asientos y valida que se puedan vender
        private async Task<(List<Vuelo> Vuelos, string? Error)> CargarVuelosConMapaAsync(List<string> ids, int cantidad)
        {
            if (ids.Count == 0 || ids.Count > 2 || ids.Any(x => !AerolineaMongoContext.IdValido(x)))
                return (new List<Vuelo>(), "Vuelo no válido.");

            var vuelos = await _context.Vuelos.Find(Builders<Vuelo>.Filter.In(v => v.Id, ids)).ToListAsync();
            vuelos = ids.Select(i => vuelos.FirstOrDefault(v => v.Id == i)).Where(v => v != null).Select(v => v!).ToList();
            if (vuelos.Count != ids.Count)
                return (vuelos, "El vuelo seleccionado no existe (RF-048).");

            var estados = await _context.EstadosVisualesAsync();
            var ocupadas = await _context.AsignacionesQueOcupanAsync(ids);
            var ahora = Reloj.Ahora;
            foreach (var v in vuelos)
            {
                Aeronave? aeronave = v.Aeronave == null ? null : await _context.Aeronaves.Find(a => a.Id == v.Aeronave.AeronaveId).FirstOrDefaultAsync();
                v.CalcularAsientos(aeronave, ocupadas, estados);
                string? motivo = v.MotivoNoVendible(cantidad, ahora);
                if (motivo != null)
                    return (vuelos, v.RutaTexto + ": " + motivo);
            }
            if (vuelos.Count == 2 && !vuelos[0].ConectaCon(vuelos[1]))
                return (vuelos, "Los vuelos no forman una conexión válida.");
            return (vuelos, null);
        }

        // Enlaza la selección (asientos) con pasajeros y vuelos para mostrar el resumen
        private async Task<List<Asignacion>> ArmarResumenAsync(List<Asignacion> seleccion, List<Pasajero> pasajeros)
        {
            var vueloIds = seleccion.Select(s => s.VueloId).Distinct().ToList();
            var vuelos = (await _context.Vuelos.Find(Builders<Vuelo>.Filter.In(v => v.Id, vueloIds)).ToListAsync()).ToDictionary(v => v.Id!);
            var resultado = new List<Asignacion>();
            foreach (var vueloId in vueloIds)
            {
                var asientos = seleccion.Where(s => s.VueloId == vueloId).OrderBy(s => s.NumeroAsiento).ToList();
                for (int i = 0; i < asientos.Count && i < pasajeros.Count; i++)
                {
                    asientos[i].Enlazar(pasajeros[i], vuelos.GetValueOrDefault(vueloId));
                    resultado.Add(asientos[i]);
                }
            }
            ViewBag.Total = resultado.Sum(a => a.ImporteTramo);
            return resultado;
        }

        private async Task CargarTiposAsync()
        {
            ViewBag.Tipos = new SelectList(await _context.CatalogoAsync("TipoDocumentoIdentidad"), "Codigo", "Descripcion");
        }

        private async Task GuardarSesionAsync<T>(string clave, T valor)
        {
            await HttpContext.Session.LoadAsync();
            HttpContext.Session.SetString(clave, JsonSerializer.Serialize(valor));
            await HttpContext.Session.CommitAsync();
        }

        private async Task<T?> LeerSesionAsync<T>(string clave)
        {
            await HttpContext.Session.LoadAsync();
            string? json = HttpContext.Session.GetString(clave);
            return string.IsNullOrEmpty(json) ? default : JsonSerializer.Deserialize<T>(json);
        }
    }
}
