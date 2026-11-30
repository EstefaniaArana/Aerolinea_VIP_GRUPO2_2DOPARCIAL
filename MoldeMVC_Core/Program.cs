using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using MoldeMVC_Core.Data;

var builder = WebApplication.CreateBuilder(args);

//************* 1) SQL SERVER: SOLO IDENTITY (base AerolineaCore_Identity) *************
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

//************* 2) MONGODB: DATOS DE LA AEROLÍNEA (base AerolineaVIP_MongoBD) *************
var mongoConexion = builder.Configuration["MongoDb:ConnectionString"]
    ?? throw new InvalidOperationException("Falta MongoDb:ConnectionString en appsettings.json.");
var mongoBase = builder.Configuration["MongoDb:DatabaseName"]
    ?? throw new InvalidOperationException("Falta MongoDb:DatabaseName en appsettings.json.");

builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoConexion));
builder.Services.AddSingleton(sp => sp.GetRequiredService<IMongoClient>().GetDatabase(mongoBase));
builder.Services.AddSingleton<AerolineaMongoContext>();

// MVC: solo se exigen los [Required] que están en las clases de metadatos
builder.Services.AddControllersWithViews(o => o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

// Sesión: guarda la selección de asientos y pasajeros mientras se arma la reserva
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(o =>
{
    o.IdleTimeout = TimeSpan.FromMinutes(20);
    o.Cookie.HttpOnly = true;
    o.Cookie.IsEssential = true;
});

//******************** 3) IDENTITY CON ROLES *********************************
builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 3;
    options.SignIn.RequireConfirmedAccount = false;
    options.User.RequireUniqueEmail = false;
})
.AddRoles<IdentityRole>()                       // habilita RoleManager y [Authorize(Roles = ...)]
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Identity/Account/Login";
    o.AccessDeniedPath = "/Identity/Account/AccessDenied";
    o.ExpireTimeSpan = TimeSpan.FromMinutes(30);   // RNF-003: la sesión expira por inactividad
    o.SlidingExpiration = true;
});

//******************** 4) LOGIN FEDERADO (MOD-13): GOOGLE *********************
// Las claves NO van en appsettings.json: se guardan con "Administrar secretos de usuario" (ver README)
var googleId = builder.Configuration["Authentication:Google:ClientId"];
var googleSecreto = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrEmpty(googleId) && !string.IsNullOrEmpty(googleSecreto))
{
    builder.Services.AddAuthentication().AddGoogle(o =>
    {
        o.ClientId = 748336863210 - 58ktlo51kjopjlirepp7u3257ik9648j.apps.googleusercontent.com;
        o.ClientSecret = GOCSPX - qdPNFjSDdYYe_tCh5xiPjtPuk4kk;
    });
}

var app = builder.Build();

//************** Migración de Identity + roles y usuarios iniciales por código **************
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync();   // crea las tablas AspNet* si faltan
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "No se pudieron aplicar las migraciones de Identity.");
    }
    try
    {
        await InicializadorIdentity.InicializarAsync(services);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "No se pudieron crear los roles/usuarios iniciales.");
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

await app.RunAsync();
