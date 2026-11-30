using Microsoft.AspNetCore.Identity;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Data
{
    // Creación POR CÓDIGO de roles y usuarios iniciales (SQL Server: AerolineaCore_Identity).
    // Se llama una vez al arrancar (Program.cs). Si ya existen, no hace nada.
    public static class InicializadorIdentity
    {
        // Usuario, correo, contraseña y rol de los perfiles iniciales
        private static readonly (string Usuario, string Correo, string Clave, string Rol)[] Usuarios =
        {
            ("superadmin", "superadmin@aerolineavip.ec", "Super123*", RolesSistema.Superusuario),
            ("admin", "admin@aerolineavip.ec", "Admin123*", RolesSistema.Administrador),
            ("counter1", "counter1@aerolineavip.ec", "Counter123*", RolesSistema.Counter),
            ("pasajero1", "pasajero1@aerolineavip.ec", "Pasajero123*", RolesSistema.Pasajero)
        };

        public static async Task InicializarAsync(IServiceProvider services)
        {
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = services.GetRequiredService<UserManager<IdentityUser>>();

            // 1) Roles: Superusuario, Administrador, Counter, Pasajero
            foreach (var rol in RolesSistema.Todos)
            {
                var existente = await roleManager.FindByNameAsync(rol);
                if (existente == null)
                    await roleManager.CreateAsync(new IdentityRole(rol));
                else if (existente.Name != rol)
                {
                    // Si la base del primer parcial lo tenía escrito distinto (ej. "SuperUsuario"), se corrige
                    existente.Name = rol;
                    await roleManager.UpdateAsync(existente);
                }
            }

            // 2) Usuarios iniciales + 3) asignación de su rol
            foreach (var u in Usuarios)
            {
                var usuario = await userManager.FindByNameAsync(u.Usuario);
                if (usuario == null)
                {
                    usuario = new IdentityUser { UserName = u.Usuario, Email = u.Correo, EmailConfirmed = true };
                    var resultado = await userManager.CreateAsync(usuario, u.Clave);
                    if (!resultado.Succeeded)
                        continue;
                }
                if (!await userManager.IsInRoleAsync(usuario, u.Rol))
                    await userManager.AddToRoleAsync(usuario, u.Rol);
            }
        }
    }
}
