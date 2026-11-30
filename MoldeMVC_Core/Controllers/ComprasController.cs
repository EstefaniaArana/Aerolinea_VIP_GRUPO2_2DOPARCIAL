using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLAS 11 y 12: compra, pago SIMULADO y confirmación (MOD-06)
    [Authorize]
    public class ComprasController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public ComprasController(AerolineaMongoContext context)
        {
            _context = context;
        }

        private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        private bool EsPersonal => User.IsInRole(RolesSistema.Superusuario) || User.IsInRole(RolesSistema.Administrador) || User.IsInRole(RolesSistema.Counter);

        // GET: Compras/Pagar/{idReserva}  -> @model Reserva
        public async Task<IActionResult> Pagar(string? id)
        {
            await _context.LiberarReservasVencidasAsync();
            var reserva = await _context.ReservaEnlazadaAsync(id);
            if (reserva == null) return NotFound();
            if (reserva.UsuarioId != UsuarioId && !EsPersonal) return Forbid();

            if (reserva.Compra?.EstaPagada == true)
                return RedirectToAction(nameof(Confirmacion), new { id });   // RF-034: no se paga dos veces
            if (!reserva.PuedePagar(Reloj.Ahora))
            {
                TempData["Error"] = "La reserva " + reserva.CodigoReserva + " no se puede pagar (estado " + Reloj.Bonito(reserva.Estado) + ").";
                return RedirectToAction("MisReservas", "Reservas");
            }

            // Clave de idempotencia: identifica este intento; si el formulario se envía dos veces no se duplica
            ViewBag.Clave = reserva.Compra?.ClaveIdempotencia ?? Guid.NewGuid().ToString();
            await CargarCatalogosPagoAsync();
            return View(reserva);
        }

        // POST: Compras/Pagar
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Pagar(string id, string clave, string? metodoPago, string? marcaTarjeta, string? numeroTarjeta, string? nombreTitular, string? vencimiento, string? cvv)
        {
            var ahora = Reloj.Ahora;
            var reserva = await _context.ReservaEnlazadaAsync(id);
            if (reserva == null) return NotFound();
            if (reserva.UsuarioId != UsuarioId && !EsPersonal) return Forbid();

            // RF-034: un reintento con una compra ya pagada no genera otro cobro
            if (reserva.Compra?.EstaPagada == true)
                return RedirectToAction(nameof(Confirmacion), new { id });
            if (!reserva.PuedePagar(ahora))
            {
                TempData["Error"] = "La reserva expiró o ya no está pendiente.";
                return RedirectToAction("MisReservas", "Reservas");
            }

            // 1) Validación del servidor (formulario de tarjeta)
            var errores = Compra.ValidarTarjeta(metodoPago, marcaTarjeta, numeroTarjeta, nombreTitular, vencimiento, cvv);
            if (errores.Count > 0)
            {
                ViewBag.Errores = errores;
                ViewBag.Clave = clave;
                ViewBag.MetodoElegido = metodoPago;
                ViewBag.MarcaElegida = marcaTarjeta;
                ViewBag.Titular = nombreTitular;
                await CargarCatalogosPagoAsync();
                return View(reserva);
            }

            // 2) Compra única por reserva (se crea en el primer intento)
            var compra = reserva.Compra;
            bool nueva = compra == null;
            if (compra == null)
            {
                compra = new Compra
                {
                    IdSql = await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Compras),
                    ReservaId = reserva.Id!,
                    FechaCompra = ahora,
                    Importe = reserva.Total,
                    Moneda = "USD",
                    Estado = "PENDIENTE",
                    ClaveIdempotencia = string.IsNullOrEmpty(clave) ? Guid.NewGuid().ToString() : clave
                };
            }

            // 3) Pago simulado (tarjeta terminada en 0000 = rechazado)
            bool aprobado = Compra.SimularAprobacion(numeroTarjeta!);
            compra.RegistrarPago(await _context.SiguienteIdSqlEmbebidoAsync("pagos"), metodoPago!, numeroTarjeta!, nombreTitular!, aprobado, ahora, reserva.CodigoReserva ?? "");
            if (aprobado)
                compra.EmitirComprobantes(await _context.SiguienteIdSqlEmbebidoAsync("comprobantes"), ahora);

            if (nueva) await _context.Compras.InsertOneAsync(compra);
            else await _context.Compras.ReplaceOneAsync(c => c.Id == compra.Id, compra);

            if (!aprobado)
            {
                TempData["Error"] = "Pago rechazado por el emisor (simulación). La reserva sigue pendiente: puede intentar con otra tarjeta.";
                return RedirectToAction(nameof(Pagar), new { id });
            }

            // 4) Pago aprobado: la reserva y sus asientos pasan a CONFIRMADA (rojo en el mapa)
            try
            {
                await _context.Reservas.UpdateOneAsync(r => r.Id == id, Builders<Reserva>.Update.Set(r => r.Estado, "CONFIRMADA").Set(r => r.FechaExpiracion, null));
                await _context.Asignaciones.UpdateManyAsync(a => a.ReservaId == id && a.Estado == "PENDIENTE", Builders<Asignacion>.Update.Set(a => a.Estado, "CONFIRMADA"));
            }
            catch (Exception)
            {
                // Compensación: si no se pudo confirmar la reserva, el pago se marca reversado
                compra.Anular(await _context.SiguienteIdSqlEmbebidoAsync("comprobantes"), ahora);
                await _context.Compras.ReplaceOneAsync(c => c.Id == compra.Id, compra);
                TempData["Error"] = "No se pudo confirmar la reserva; el pago fue reversado.";
                return RedirectToAction("MisReservas", "Reservas");
            }

            TempData["Ok"] = "Pago aprobado. Su reserva " + reserva.CodigoReserva + " está confirmada.";
            return RedirectToAction(nameof(Confirmacion), new { id });
        }

        // Métodos de pago y marcas de tarjeta desde la colección "catalogos"
        private async Task CargarCatalogosPagoAsync()
        {
            ViewBag.Metodos = await _context.CatalogoAsync("MetodoPago");
            ViewBag.Marcas = await _context.CatalogoAsync("MarcaTarjeta");
        }

        // PANTALLA 12: CONFIRMACIÓN  -> @model Reserva
        public async Task<IActionResult> Confirmacion(string? id)
        {
            var reserva = await _context.ReservaEnlazadaAsync(id);
            if (reserva == null) return NotFound();
            if (reserva.UsuarioId != UsuarioId && !EsPersonal) return Forbid();
            ViewBag.Ahora = Reloj.Ahora;
            return View(reserva);
        }
    }
}
