using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLA 16: comprobantes (MOD-08). Un cliente solo ve los suyos (RF-033).
    [Authorize]
    public class ComprobantesController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public ComprobantesController(AerolineaMongoContext context)
        {
            _context = context;
        }

        private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        private bool EsPersonal => User.IsInRole(RolesSistema.Superusuario) || User.IsInRole(RolesSistema.Administrador) || User.IsInRole(RolesSistema.Counter);

        // GET: Comprobantes  -> @model List<Compra> (cada compra trae sus comprobantes embebidos)
        public async Task<IActionResult> Index(string? tipo, string? codigo)
        {
            var filtroReservas = EsPersonal ? Builders<Reserva>.Filter.Empty : Builders<Reserva>.Filter.Eq(r => r.UsuarioId, UsuarioId);
            if (!string.IsNullOrWhiteSpace(codigo))
                filtroReservas &= Builders<Reserva>.Filter.Eq(r => r.CodigoReserva, codigo.Trim().ToUpper());

            var reservas = (await _context.Reservas.Find(filtroReservas).ToListAsync()).ToDictionary(r => r.Id!);
            var compras = await _context.Compras.Find(Builders<Compra>.Filter.In(c => c.ReservaId, reservas.Keys))
                .SortByDescending(c => c.FechaCompra).ToListAsync();
            foreach (var c in compras)
                c.Enlazar(reservas.GetValueOrDefault(c.ReservaId));

            ViewBag.Tipo = tipo;
            ViewBag.Codigo = codigo;
            ViewBag.Tipos = await _context.CatalogoAsync("TipoComprobante");
            return View(compras.Where(c => c.Comprobantes.Any(x => string.IsNullOrEmpty(tipo) || x.Tipo == tipo)).ToList());
        }

        // GET: Comprobantes/Ver/{idCompra}?numero=ACAD-000001  -> @model Compra
        public async Task<IActionResult> Ver(string? id, string? numero)
        {
            if (!AerolineaMongoContext.IdValido(id)) return NotFound();
            var compra = await _context.Compras.Find(c => c.Id == id).FirstOrDefaultAsync();
            if (compra == null) return NotFound();

            var reserva = await _context.ReservaEnlazadaAsync(compra.ReservaId);
            if (reserva == null || (reserva.UsuarioId != UsuarioId && !EsPersonal))
                return Forbid();                                  // RF-033: comprobante ajeno
            var comprobante = compra.Comprobantes.FirstOrDefault(c => c.Numero == numero);
            if (comprobante == null) return NotFound();

            compra.Enlazar(reserva);
            ViewBag.Comprobante = comprobante;
            ViewBag.Emisor = await _context.DatosEmisor.Find(FilterDefinition<DatosEmisor>.Empty).FirstOrDefaultAsync();
            return View(compra);
        }
    }
}
