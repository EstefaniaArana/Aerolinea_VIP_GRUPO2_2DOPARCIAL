using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // MOD-11: GESTIÓN DE ROLES (CRUD + asignación). Solo Superusuario y Administrador.
    // Tablas: AspNetRoles y AspNetUserRoles en SQL Server (AerolineaCore_Identity).
    [Authorize(Roles = RolesSistema.Admins)]
    public class RolesController : Controller
    {
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly UserManager<IdentityUser> _userManager;

        public RolesController(RoleManager<IdentityRole> roleManager, UserManager<IdentityUser> userManager)
        {
            _roleManager = roleManager;
            _userManager = userManager;
        }

        // GET: Roles  -> @model List<IdentityRole>
        public async Task<IActionResult> Index()
        {
            var roles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            var conteo = new Dictionary<string, int>();      // rol -> número de usuarios
            foreach (var r in roles)
                conteo[r.Id] = (await _userManager.GetUsersInRoleAsync(r.Name!)).Count;
            ViewBag.Conteo = conteo;
            return View(roles);
        }

        // GET: Roles/Create
        [Authorize(Roles = RolesSistema.Superusuario)]
        public IActionResult Create() => View(new IdentityRole());

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesSistema.Superusuario)]
        public async Task<IActionResult> Create([Bind("Name")] IdentityRole rol)
        {
            rol.Name = rol.Name?.Trim();
            if (string.IsNullOrWhiteSpace(rol.Name) || rol.Name.Length < 3)
                ModelState.AddModelError("Name", "El nombre del rol debe tener al menos 3 caracteres.");
            else if (await _roleManager.RoleExistsAsync(rol.Name))
                ModelState.AddModelError("Name", "Ya existe un rol con ese nombre.");   // nombre único

            if (!ModelState.IsValid) return View(rol);
            var r = await _roleManager.CreateAsync(new IdentityRole(rol.Name!));
            TempData[r.Succeeded ? "Ok" : "Error"] = r.Succeeded ? "Rol creado." : string.Join(" ", r.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Index));
        }

        // GET: Roles/Edit/5
        [Authorize(Roles = RolesSistema.Superusuario)]
        public async Task<IActionResult> Edit(string? id)
        {
            var rol = id == null ? null : await _roleManager.FindByIdAsync(id);
            if (rol == null) return NotFound();
            return View(rol);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesSistema.Superusuario)]
        public async Task<IActionResult> Edit(string id, [Bind("Id,Name")] IdentityRole datos)
        {
            var rol = await _roleManager.FindByIdAsync(id);
            if (rol == null) return NotFound();
            if (RolesSistema.Todos.Contains(rol.Name))
                ModelState.AddModelError("Name", "Los 4 roles del sistema no se renombran.");
            else if (string.IsNullOrWhiteSpace(datos.Name) || datos.Name.Trim().Length < 3)
                ModelState.AddModelError("Name", "El nombre debe tener al menos 3 caracteres.");
            else if (await _roleManager.RoleExistsAsync(datos.Name.Trim()))
                ModelState.AddModelError("Name", "Ya existe un rol con ese nombre.");
            if (!ModelState.IsValid) return View(rol);

            rol.Name = datos.Name!.Trim();
            await _roleManager.UpdateAsync(rol);
            TempData["Ok"] = "Rol actualizado.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Roles/Delete/5
        [Authorize(Roles = RolesSistema.Superusuario)]
        public async Task<IActionResult> Delete(string? id)
        {
            var rol = id == null ? null : await _roleManager.FindByIdAsync(id);
            if (rol == null) return NotFound();
            ViewBag.Usuarios = (await _userManager.GetUsersInRoleAsync(rol.Name!)).Count;
            return View(rol);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesSistema.Superusuario)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var rol = await _roleManager.FindByIdAsync(id);
            if (rol == null) return NotFound();
            // REGLA MOD-11: un rol con usuarios asignados no se elimina
            if (RolesSistema.Todos.Contains(rol.Name))
                TempData["Error"] = "Los roles del sistema no se eliminan.";
            else if ((await _userManager.GetUsersInRoleAsync(rol.Name!)).Count > 0)
                TempData["Error"] = "No se puede eliminar: el rol tiene usuarios asignados.";
            else
            {
                await _roleManager.DeleteAsync(rol);
                TempData["Ok"] = "Rol eliminado.";
            }
            return RedirectToAction(nameof(Index));
        }

        // GET: Roles/Asignar?usuarioId=...  -> @model IdentityUser
        public async Task<IActionResult> Asignar(string? usuarioId)
        {
            var usuario = usuarioId == null ? null : await _userManager.FindByIdAsync(usuarioId);
            if (usuario == null) return NotFound();
            ViewBag.RolesActuales = await _userManager.GetRolesAsync(usuario);
            var todos = await _roleManager.Roles.Select(r => r.Name!).ToListAsync();
            ViewBag.RolesDisponibles = new SelectList(PermitidosPara(todos));
            return View(usuario);
        }

        // POST: asigna o quita un rol (acción = "asignar" | "quitar")
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Asignar(string usuarioId, string rol, string accion)
        {
            var usuario = await _userManager.FindByIdAsync(usuarioId);
            if (usuario == null) return NotFound();

            var todos = await _roleManager.Roles.Select(r => r.Name!).ToListAsync();
            // SEGURIDAD (validado en el servidor): el Administrador no puede dar ni quitar privilegios elevados
            if (!PermitidosPara(todos).Contains(rol))
                TempData["Error"] = "No tiene permiso para gestionar el rol " + rol + ".";
            else if (usuario.UserName == User.Identity?.Name)
                TempData["Error"] = "No puede cambiar sus propios roles.";
            else if (await _userManager.IsInRoleAsync(usuario, RolesSistema.Superusuario) && !User.IsInRole(RolesSistema.Superusuario))
                TempData["Error"] = "No puede modificar a un Superusuario.";
            else
            {
                var r = accion == "quitar" ? await _userManager.RemoveFromRoleAsync(usuario, rol) : await _userManager.AddToRoleAsync(usuario, rol);
                TempData[r.Succeeded ? "Ok" : "Error"] = r.Succeeded ? "Roles actualizados." : string.Join(" ", r.Errors.Select(e => e.Description));
            }
            return RedirectToAction(nameof(Asignar), new { usuarioId });
        }

        // Superusuario: todos los roles. Administrador: Counter, Pasajero y roles nuevos (no elevados)
        private List<string> PermitidosPara(List<string> todos) =>
            User.IsInRole(RolesSistema.Superusuario)
                ? todos
                : todos.Where(r => r != RolesSistema.Superusuario && r != RolesSistema.Administrador).ToList();
    }
}
