using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLA 1: página de inicio pública (búsqueda + destinos). Datos desde MongoDB.
    public class HomeController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ILogger<HomeController> _logger;

        public HomeController(AerolineaMongoContext context, ILogger<HomeController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: Home  -> @model List<Ruta> (tarjetas de destinos desde Quito y Galápagos)
        public async Task<IActionResult> Index()
        {
            var rutas = new List<Ruta>();
            try
            {
                var aeropuertos = await _context.Aeropuertos.Find(a => a.Activo).SortBy(a => a.Localidad).ToListAsync();
                ViewBag.Origenes = new SelectList(aeropuertos, "CodigoIATA", "Texto", "UIO");
                rutas = await _context.Rutas.Find(r => r.Activa).SortBy(r => r.IdSql).ToListAsync();
            }
            catch (Exception ex)
            {
                // RT-08: no se muestra el detalle técnico al usuario
                _logger.LogError(ex, "Home/Index");
                ViewBag.Error = "No se pudieron cargar los datos de vuelos. Intente más tarde.";
                ViewBag.Origenes = new SelectList(new List<string>());
            }
            ViewBag.Hoy = DateTime.Today.ToString("yyyy-MM-dd");
            return View(rutas);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
