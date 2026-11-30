# Aerolínea VIP · ASP.NET Core 9 (asíncrono) · SQL Server + MongoDB
Primera entrega — Segundo Parcial · Grupo 02 · Desarrollo Web (ESPE)

Monolito MVC sobre **MoldeMVC_Core**: Controllers / Data / Models / Views / wwwroot. Sin ViewModels, DTOs, Services ni Repositories.

| Motor | Base | Qué guarda |
|---|---|---|
| SQL Server | `AerolineaCore_Identity` | Solo Identity: AspNetUsers, AspNetRoles, AspNetUserRoles… |
| MongoDB | `AerolineaVIP_MongoBD` | catalogos, aeropuertos, rutas, aeronaves, vuelos, pasajeros, itinerarios, reservas, asignaciones, compras, datosEmisor |

## 1. Cómo ejecutar
1. MongoDB (si la base aún no está cargada), en `database/`:
   ```
   mongosh --file 01_Estructura_AerolineaVIP_Mongo.js
   mongosh --file 02_Datos_AerolineaVIP_Mongo.js
   ```
2. SQL Server: abrir `database/Core_AerolineaVipIdentity.sql` en SSMS y ejecutar (F5). Es opcional: al arrancar, `Program.cs` aplica la migración de Identity si faltan tablas.
3. Abrir `MoldeMVC_Core.slnx` > Compilar > Recompilar solución (restaura `MongoDB.Driver` y `Microsoft.AspNetCore.Authentication.Google`).
4. F5 con el perfil **http**.
5. Como los vuelos de los scripts (oct/nov 2026) ya pasaron: entrar como `admin` > Administración > Vuelos > **Crear programación** (genera 7 días de vuelos respetando días y horarios de cada frecuencia). Luego buscar vuelos y reservar.

### Usuarios creados por código (Data/InicializadorIdentity.cs)
| Usuario | Contraseña | Rol |
|---|---|---|
| superadmin | Super123* | Superusuario |
| admin | Admin123* | Administrador |
| counter1 | Counter123* | Counter |
| pasajero1 | Pasajero123* | Pasajero |

Tarjetas de prueba: `4111111111111111` (aprobada) · `4111111111110000` (rechazada) · vencimiento `12/28` · CVV `123`.

## 2. Cambios de conexión (Program.cs y appsettings.json)
**appsettings.json**
```json
"ConnectionStrings": { "DefaultConnection": "Server=.;Database=AerolineaCore_Identity;User Id=sa;Password=123;MultipleActiveResultSets=true;TrustServerCertificate=True" },
"MongoDb": { "ConnectionString": "mongodb://localhost:27017", "DatabaseName": "AerolineaVIP_MongoBD" }
```
Si su SQL Server tiene instancia con nombre: `Server=.\\SQLEXPRESS`.

**Program.cs**: (1) `ApplicationDbContext` con `UseSqlServer` solo para Identity; (2) `IMongoClient`, `IMongoDatabase` y `AerolineaMongoContext` como Singleton; (3) `AddDefaultIdentity<IdentityUser>().AddRoles<IdentityRole>()`; (4) Google si hay claves; (5) `AddDistributedMemoryCache` + `AddSession` (selección de asientos); (6) al iniciar: `MigrateAsync()` + `InicializadorIdentity.InicializarAsync()`.

## 3. Login federado con Google (MOD-13)
Las claves NO van en appsettings.json. Clic derecho en el proyecto > **Administrar secretos de usuario**:
```json
{ "Authentication": { "Google": { "ClientId": "xxx.apps.googleusercontent.com", "ClientSecret": "xxx" } } }
```
En Google Cloud Console > Credenciales > ID de cliente OAuth (Aplicación web), URI de redirección: `http://localhost:5096/signin-google`. Sin claves, la app funciona igual y el botón no aparece. Las cuentas nuevas por Google entran con el rol **Pasajero**.

## 4. MongoDB sin atributos Bson
Los Models no tienen `[BsonId]`, `[BsonRepresentation]`, `[BsonIgnore]` ni `[BsonIgnoreExtraElements]`. El mapeo está en `Data/AerolineaMongoContext.cs` con **convenciones**:
- `CamelCaseElementNameConvention`: `FechaOperacion` ⇄ `fechaOperacion`.
- `IgnoreExtraElementsConvention(true)`.
- `ObjectIdComoTextoConvention`: `Id` y todo `*Id` string ⇄ ObjectId (menos `UsuarioId`, que es el Id de AspNetUsers).
- Lo calculado vive en propiedades de solo lectura y campos privados de las clases parciales `*_Calculos.cs`: MongoDB no los guarda.

## 5. Models: entidad + parciales
| Archivo | Contenido |
|---|---|
| `Pasajero.cs` | Entidad (`public partial class`) = documento de la colección |
| `Pasajero_Validaciones.cs` | `[ModelMetadataType]` + clase Metadata con `[Required]`, `[DataType]`, `[Display]` + `IValidatableObject` (cédula) |
| `Pasajero_Calculos.cs` | Reglas de negocio con Dictionary y LINQ (edad, viajes, normalizar) |

Igual para Aeropuerto, Ruta, Aeronave, Vuelo, Itinerario, Reserva, Asignacion y Compra.
Reglas clave: RT-01 (7 asientos), RT-02 (día de frecuencia), RT-03 (sin solapamiento), RF-017 (pasajero duplicado), RF-034 (idempotencia del pago), transiciones de estado de la reserva, expiración de 15 min, ventana de check-in 24 h a 1 h, compensación ante choque de asientos.

## 6. Controlador nuevo (scaffolding)
EF Scaffolding no sirve para MongoDB (no es DbContext). Se crea así: clic derecho en Controllers > Agregar > Clase… > `XController.cs`, se inyecta `AerolineaMongoContext` en el constructor y se escriben las acciones `async Task<IActionResult>` (Index/Details/Create/Edit/Delete). Para las vistas: clic derecho en la carpeta > Agregar > Vista… > **Vista de Razor** > plantilla (List, Create, Edit, Details, Delete) + clase de modelo (ej. `Pasajero`) **sin** contexto de datos. Para Identity (Login/Register) se usa Agregar > Nuevo elemento con scaffolding > Identidad.

## 7. Entregables de la sección 4 (Instrucciones)
| # | Entregable | Dónde |
|---|---|---|
| 1 | Home propio | Views/Home/Index |
| 2-5 | Superusuario, administrador, roles y usuarios por código | Data/InicializadorIdentity.cs |
| 6 | Asignación de roles por código | idem |
| 7 | CRUD de tablas administrables | Aeropuerto, Ruta (+frecuencias), Aeronave, Vuelo, Itinerario, Pasajero |
| 8 | Login con usuario y contraseña | Areas/Identity/Pages/Account/Login |
| 9 | Registro con usuario, correo, contraseña y rol (validado en servidor) | Account/Register |
| 10 | 21 interfaces | ver tabla 8 |
| 11 | Mapa de navegación | _Layout (público / cliente / counter / administración) |
| 12 | Dos bases de datos + scripts | database/ |
| 13 | Login federado | Google (sección 3) |
| 14 | Dashboard | Admin/Index |
| 15 | Gestión de roles | Roles (CRUD + Asignar) |
| 16 | Async en todo | todos los controladores y acceso a datos |

## 8. Las 21 pantallas
1 Home · 2 Login · 3 Registro · 4 ForgotPassword · 5 Vuelos/Buscar · 6 Vuelos/Resultados · 7 Vuelos/Disponibilidad · 8 Reservas/SeleccionAsiento · 9 Reservas/DatosPasajeros · 10 Reservas/Resumen · 11 Compras/Pagar · 12 Compras/Confirmacion · 13 Reservas/MisReservas · 14 Reservas/Gestionar · 15 CheckIn · 16 Comprobantes (Index/Ver) · 17 Admin (Dashboard) · 18 Vuelo + Itinerario · 19 Aeronave · 20 Usuarios + Pasajero + Reserva · 21 Reportes (con exportar CSV).

## 9. Fuera de esta entrega
Auditoría, bloqueo avanzado de asientos, pruebas XUnit (segunda entrega), Fase 6 y validación QA.
