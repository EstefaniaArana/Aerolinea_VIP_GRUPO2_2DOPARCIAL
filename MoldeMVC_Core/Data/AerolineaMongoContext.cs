using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.IdGenerators;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Data
{
    // CONTEXTO DE MONGODB (base AerolineaVIP_MongoBD): equivale al DbContext de EF, pero con el driver oficial.
    // Las reglas de mapeo van AQUÍ (convenciones), así los Models quedan limpios: sin atributos Bson.
    public class AerolineaMongoContext
    {
        public IMongoDatabase Database { get; }
        public IMongoCollection<Catalogo> Catalogos { get; }
        public IMongoCollection<Aeropuerto> Aeropuertos { get; }
        public IMongoCollection<Ruta> Rutas { get; }
        public IMongoCollection<Aeronave> Aeronaves { get; }
        public IMongoCollection<Vuelo> Vuelos { get; }
        public IMongoCollection<Pasajero> Pasajeros { get; }
        public IMongoCollection<Itinerario> Itinerarios { get; }
        public IMongoCollection<Reserva> Reservas { get; }
        public IMongoCollection<Asignacion> Asignaciones { get; }
        public IMongoCollection<Compra> Compras { get; }
        public IMongoCollection<DatosEmisor> DatosEmisor { get; }

        // Se ejecuta UNA sola vez: registra las convenciones de mapeo
        static AerolineaMongoContext()
        {
            var convenciones = new ConventionPack
            {
                new CamelCaseElementNameConvention(),      // FechaOperacion (C#) <-> fechaOperacion (Mongo)
                new IgnoreExtraElementsConvention(true),   // ignora campos del documento que no están en la clase
                new ObjectIdComoTextoConvention()          // Id y *Id (string en C#) <-> ObjectId en Mongo
            };
            ConventionRegistry.Register("AerolineaVIP", convenciones, t => t.Namespace == "MoldeMVC_Core.Models");

            // decimal como número (Decimal128) para cumplir el validador $jsonSchema "number"
            // y fechas leídas tal como están guardadas (hora de Ecuador marcada como UTC, ver Models/RolesSistema.cs > Reloj)
            try { BsonSerializer.RegisterSerializer(new DecimalSerializer(BsonType.Decimal128)); } catch (BsonSerializationException) { }
            try { BsonSerializer.RegisterSerializer(new DateTimeSerializer(DateTimeKind.Utc)); } catch (BsonSerializationException) { }
        }

        public AerolineaMongoContext(IMongoDatabase database)
        {
            Database = database;
            Catalogos = database.GetCollection<Catalogo>("catalogos");
            Aeropuertos = database.GetCollection<Aeropuerto>("aeropuertos");
            Rutas = database.GetCollection<Ruta>("rutas");
            Aeronaves = database.GetCollection<Aeronave>("aeronaves");
            Vuelos = database.GetCollection<Vuelo>("vuelos");
            Pasajeros = database.GetCollection<Pasajero>("pasajeros");
            Itinerarios = database.GetCollection<Itinerario>("itinerarios");
            Reservas = database.GetCollection<Reserva>("reservas");
            Asignaciones = database.GetCollection<Asignacion>("asignaciones");
            Compras = database.GetCollection<Compra>("compras");
            DatosEmisor = database.GetCollection<DatosEmisor>("datosEmisor");
        }

        // ¿El texto es un ObjectId válido? (evita errores con ids manipulados en la URL)
        public static bool IdValido(string? id) => !string.IsNullOrEmpty(id) && ObjectId.TryParse(id, out _);

        // Siguiente idSql de una colección (las colecciones conservan el Id de SQL Server)
        public static async Task<int> SiguienteIdSqlAsync<T>(IMongoCollection<T> coleccion)
        {
            var ultimo = await coleccion.Find(FilterDefinition<T>.Empty)
                .Sort(Builders<T>.Sort.Descending("idSql"))
                .Limit(1)
                .Project(Builders<T>.Projection.Include("idSql"))
                .FirstOrDefaultAsync();
            return ultimo == null || !ultimo.Contains("idSql") ? 1 : ultimo["idSql"].ToInt32() + 1;
        }

        // ---------- Catálogos ----------
        public async Task<List<Catalogo>> CatalogoAsync(string tipo) =>
            await Catalogos.Find(c => c.Tipo == tipo).SortBy(c => c.Codigo).ToListAsync();

        // Diccionario código -> descripción (ej. CEDULA -> Cédula de identidad)
        public async Task<Dictionary<string, string>> DescripcionesAsync(string tipo) =>
            (await CatalogoAsync(tipo)).ToDictionary(c => c.Codigo, c => c.Descripcion);

        // Diccionario estado de asignación -> estado visual (PENDIENTE -> RESERVADO, CONFIRMADA -> OCUPADO)
        public async Task<Dictionary<string, string>> EstadosVisualesAsync() =>
            (await CatalogoAsync("EstadoAsignacion")).Where(c => c.EstadoVisual != null).ToDictionary(c => c.Codigo, c => c.EstadoVisual!);

        // Asignaciones que ocupan asiento (estados con ocupaInventario = true en el catálogo)
        public async Task<List<Asignacion>> AsignacionesQueOcupanAsync(IEnumerable<string> vueloIds)
        {
            var estados = await Catalogos.Find(c => c.Tipo == "EstadoAsignacion" && c.OcupaInventario == true)
                .Project(c => c.Codigo).ToListAsync();
            if (estados.Count == 0) estados = Asignacion.EstadosQueOcupan.ToList();

            var ids = vueloIds.Where(IdValido).Distinct().ToList();
            var filtro = Builders<Asignacion>.Filter.In(a => a.VueloId, ids)
                       & Builders<Asignacion>.Filter.In(a => a.Estado, estados);
            return await Asignaciones.Find(filtro).ToListAsync();
        }

        // ---------- Reglas que tocan varias colecciones ----------

        // DP-07: reservas PENDIENTES vencidas -> EXPIRADA; sus asientos se liberan y su compra pendiente se anula
        public async Task LiberarReservasVencidasAsync()
        {
            var ahora = Reloj.Ahora;
            var vencidas = await Reservas.Find(r => r.Estado == "PENDIENTE" && r.FechaExpiracion != null && r.FechaExpiracion < ahora)
                .ToListAsync();
            foreach (var r in vencidas)
            {
                await Reservas.UpdateOneAsync(x => x.Id == r.Id && x.Estado == "PENDIENTE", Builders<Reserva>.Update.Set(x => x.Estado, "EXPIRADA"));
                await Asignaciones.UpdateManyAsync(a => a.ReservaId == r.Id && a.Estado == "PENDIENTE", Builders<Asignacion>.Update.Set(a => a.Estado, "LIBERADA"));
                await Compras.UpdateManyAsync(c => c.ReservaId == r.Id && c.Estado == "PENDIENTE", Builders<Compra>.Update.Set(c => c.Estado, "ANULADA"));
            }
        }

        // Carga vuelos y deja calculada su ocupación
        public async Task<List<Vuelo>> VuelosConOcupacionAsync(FilterDefinition<Vuelo> filtro)
        {
            var vuelos = await Vuelos.Find(filtro).SortBy(v => v.FechaOperacion).ThenBy(v => v.Frecuencia.HoraSalida).ToListAsync();
            var asignaciones = await AsignacionesQueOcupanAsync(vuelos.Select(v => v.Id!));
            Vuelo.CalcularOcupacion(vuelos, asignaciones);
            return vuelos;
        }

        // Enlaza reservas con sus asignaciones, pasajeros, vuelos (con código de asiento) y compra
        public async Task<List<Reserva>> EnlazarReservasAsync(List<Reserva> reservas)
        {
            var ids = reservas.Select(r => r.Id!).ToList();
            var asignaciones = await Asignaciones.Find(Builders<Asignacion>.Filter.In(a => a.ReservaId, ids)).ToListAsync();
            var compras = await Compras.Find(Builders<Compra>.Filter.In(c => c.ReservaId, ids)).ToListAsync();

            var pasajeros = (await Pasajeros.Find(Builders<Pasajero>.Filter.In(p => p.Id, asignaciones.Select(a => a.PasajeroId).Distinct())).ToListAsync())
                .ToDictionary(p => p.Id!);
            var vuelos = (await Vuelos.Find(Builders<Vuelo>.Filter.In(v => v.Id, asignaciones.Select(a => a.VueloId).Distinct())).ToListAsync())
                .ToDictionary(v => v.Id!);
            var aeronaves = (await Aeronaves.Find(FilterDefinition<Aeronave>.Empty).ToListAsync())
                .ToDictionary(a => a.Id!, a => a.CodigosPorNumero());

            foreach (var a in asignaciones)
            {
                var vuelo = vuelos.GetValueOrDefault(a.VueloId);
                string? codigo = null;
                if (vuelo?.Aeronave != null && aeronaves.TryGetValue(vuelo.Aeronave.AeronaveId, out var codigos))
                    codigo = codigos.GetValueOrDefault(a.NumeroAsiento);
                a.Enlazar(pasajeros.GetValueOrDefault(a.PasajeroId), vuelo, codigo);
            }

            foreach (var r in reservas)
            {
                var compra = compras.Where(c => c.ReservaId == r.Id).OrderByDescending(c => c.IdSql).FirstOrDefault();
                compra?.Enlazar(r);
                r.Enlazar(asignaciones, compra);
            }
            return reservas;
        }

        public async Task<Reserva?> ReservaEnlazadaAsync(string? id)
        {
            if (!IdValido(id)) return null;
            var reserva = await Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
            if (reserva == null) return null;
            return (await EnlazarReservasAsync(new List<Reserva> { reserva }))[0];
        }

        // Siguiente IdSql de un arreglo embebido (pagos, comprobantes o check-in)
        public async Task<int> SiguienteIdSqlEmbebidoAsync(string tipo)
        {
            if (tipo == "checkIn")
            {
                var conCheckIn = await Asignaciones.Find(a => a.CheckIn != null).ToListAsync();
                return conCheckIn.Select(a => a.CheckIn!.IdSql).DefaultIfEmpty(0).Max() + 1;
            }
            var compras = await Compras.Find(FilterDefinition<Compra>.Empty).ToListAsync();
            var ids = tipo == "pagos" ? compras.SelectMany(c => c.Pagos).Select(p => p.IdSql)
                                      : compras.SelectMany(c => c.Comprobantes).Select(c => c.IdSql);
            return ids.DefaultIfEmpty(0).Max() + 1;
        }
    }

    // CONVENCIÓN: los string "Id" y los que terminan en "Id" se guardan como ObjectId en MongoDB
    // (menos UsuarioId, que es el Id de AspNetUsers en SQL Server). Reemplaza a [BsonRepresentation].
    public class ObjectIdComoTextoConvention : ConventionBase, IMemberMapConvention
    {
        public void Apply(BsonMemberMap memberMap)
        {
            string nombre = memberMap.MemberName;
            if (memberMap.MemberType != typeof(string) || nombre == "UsuarioId")
                return;
            if (nombre == "Id" || nombre.EndsWith("Id"))
            {
                memberMap.SetSerializer(new StringSerializer(BsonType.ObjectId));
                if (nombre == "Id")
                    memberMap.SetIdGenerator(StringObjectIdGenerator.Instance);   // genera el _id al insertar
            }
        }
    }
}
