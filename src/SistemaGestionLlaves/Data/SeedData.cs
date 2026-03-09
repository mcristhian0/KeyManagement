using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
using SistemaGestionLlaves.Models;
using SistemaGestionLlaves.Security;

namespace SistemaGestionLlaves.Data;

/// <summary>
/// Datos semilla iniciales del sistema.
/// Se ejecuta al arrancar si la BD está vacía.
/// </summary>
public static class SeedData
{
    public static async Task InicializarAsync(ApplicationDbContext context)
    {
        // ── Tipos de Ambiente ────────────────────────────────
        if (!context.TiposAmbiente.Any())
        {
            context.TiposAmbiente.AddRange(
                new TipoAmbiente { NombreTipo = "Oficina" },
                new TipoAmbiente { NombreTipo = "Laboratorio" },
                new TipoAmbiente { NombreTipo = "Depósito" },
                new TipoAmbiente { NombreTipo = "Área común" },
                new TipoAmbiente { NombreTipo = "Otro" }
            );
            await context.SaveChangesAsync();
        }

        // ── Roles ────────────────────────────────────────────
        await AsegurarRolesAsync(context);

        // ── Turnos ───────────────────────────────────────────
        if (!context.Turnos.Any())
        {
            context.Turnos.AddRange(
                new Turno
                {
                    Nombre = "Jornada completa",
                    HoraInicio = new TimeOnly(0, 0),
                    HoraFin = new TimeOnly(23, 59),
                    Orden = 1,
                    EsJornadaCompleta = true,
                    Estado = "A"
                },
                new Turno
                {
                    Nombre = "Mañana",
                    HoraInicio = new TimeOnly(7, 0),
                    HoraFin = new TimeOnly(12, 0),
                    Orden = 2,
                    EsJornadaCompleta = false,
                    Estado = "A"
                },
                new Turno
                {
                    Nombre = "Tarde",
                    HoraInicio = new TimeOnly(13, 0),
                    HoraFin = new TimeOnly(18, 0),
                    Orden = 3,
                    EsJornadaCompleta = false,
                    Estado = "A"
                },
                new Turno
                {
                    Nombre = "Noche",
                    HoraInicio = new TimeOnly(18, 30),
                    HoraFin = new TimeOnly(22, 0),
                    Orden = 4,
                    EsJornadaCompleta = false,
                    Estado = "A"
                }
            );

            await context.SaveChangesAsync();
        }

        // ── Compatibilidad reservas antiguas ────────────────
        var idTurnoJornadaCompleta = context.Turnos
            .Where(t => t.Estado == "A" && t.EsJornadaCompleta)
            .Select(t => t.IdTurno)
            .FirstOrDefault();

        if (idTurnoJornadaCompleta > 0)
        {
            var reservasSinDetalle = await context.Reservas
                .Include(r => r.ReservaTurnos)
                .Where(r => !r.ReservaTurnos.Any())
                .ToListAsync();

            foreach (var reserva in reservasSinDetalle)
            {
                var fechaInicio = DateOnly.FromDateTime(reserva.FechaInicio);
                var fechaFin = DateOnly.FromDateTime(reserva.FechaFin);

                for (var fecha = fechaInicio; fecha <= fechaFin; fecha = fecha.AddDays(1))
                {
                    reserva.ReservaTurnos.Add(new ReservaTurno
                    {
                        Fecha = fecha,
                        IdTurno = idTurnoJornadaCompleta
                    });
                }
            }

            if (reservasSinDetalle.Count > 0)
            {
                await context.SaveChangesAsync();
            }
        }

        // ── Permisos básicos ─────────────────────────────────
        if (!context.Permisos.Any())
        {
            context.Permisos.AddRange(
                new Permiso { NombrePermiso = "ver_dashboard", Descripcion = "Ver tablero principal" },
                new Permiso { NombrePermiso = "gestionar_llaves", Descripcion = "Crear, editar llaves" },
                new Permiso { NombrePermiso = "gestionar_ambientes", Descripcion = "Crear, editar ambientes" },
                new Permiso { NombrePermiso = "gestionar_personas", Descripcion = "Crear, editar personas" },
                new Permiso { NombrePermiso = "gestionar_usuarios", Descripcion = "Crear, editar usuarios del sistema" },
                new Permiso { NombrePermiso = "registrar_prestamo", Descripcion = "Registrar préstamo de llave" },
                new Permiso { NombrePermiso = "registrar_devolucion", Descripcion = "Registrar devolución de llave" },
                new Permiso { NombrePermiso = "gestionar_reservas", Descripcion = "Crear, cancelar reservas" },
                new Permiso { NombrePermiso = "ver_auditoria", Descripcion = "Ver registros de auditoría" },
                new Permiso { NombrePermiso = "ver_reportes", Descripcion = "Acceder a reportes" }
            );
            await context.SaveChangesAsync();
        }

        // ── Usuario Administrador por defecto ────────────────
        // Se verifica por nombre de usuario, no por "si hay alguna persona",
        // para que el seeder sea idempotente en cualquier estado de la BD.
        const string adminUsername = "admin";
        const string adminPassword = "password";

        var usuarioAdminExistente = context.Usuarios
            .FirstOrDefault(u => u.NombreUsuario == adminUsername);

        if (usuarioAdminExistente == null)
        {
            // Buscar o crear la Persona del admin
            var personaAdmin = context.Personas.FirstOrDefault(p => p.Ci == "00000000")
                ?? new Persona
                {
                    Nombres  = "Administrador",
                    Apellidos = "Sistema",
                    Ci       = "00000000",
                    Correo   = "admin@upds.edu.bo",
                    Estado   = "A"
                };

            if (personaAdmin.IdPersona == 0)
            {
                context.Personas.Add(personaAdmin);
                await context.SaveChangesAsync();
            }

            var rolAdmin = context.Roles.First(r => r.NombreRol == AppRoles.Admin);

            context.Usuarios.Add(new Usuario
            {
                IdPersona    = personaAdmin.IdPersona,
                IdRol        = rolAdmin.IdRol,
                NombreUsuario = adminUsername,
                PasswordHash  = BCrypt.Net.BCrypt.HashPassword(adminPassword),
                FechaInicio   = DateTime.UtcNow,
                Estado        = "A"
            });
            await context.SaveChangesAsync();
        }
        else
        {
            bool requiereActualizarHash;

            try
            {
                requiereActualizarHash = !BCrypt.Net.BCrypt.Verify(adminPassword, usuarioAdminExistente.PasswordHash);
            }
            catch (BCrypt.Net.SaltParseException)
            {
                requiereActualizarHash = true;
            }

            if (requiereActualizarHash)
            {
                // El admin existe pero con hash inválido o distinto → actualizar al hash correcto
                usuarioAdminExistente.PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword);
                await context.SaveChangesAsync();
            }
        }

        // ── Ambientes de prueba ──────────────────────────────
        if (!context.Ambientes.Any())
        {
            var tipoOficina = context.TiposAmbiente.First(t => t.NombreTipo == "Oficina");
            var tipoLab     = context.TiposAmbiente.First(t => t.NombreTipo == "Laboratorio");
            var tipoCom     = context.TiposAmbiente.First(t => t.NombreTipo == "Área común");

            context.Ambientes.AddRange(
                new Ambiente { Codigo = "A-101", Nombre = "Oficina Administración",   Ubicacion = "Piso 1 - Bloque A", IdTipo = tipoOficina.IdTipo, Estado = "A" },
                new Ambiente { Codigo = "LAB-01", Nombre = "Laboratorio de Cómputo 1", Ubicacion = "Piso 2 - Bloque B", IdTipo = tipoLab.IdTipo,     Estado = "A" },
                new Ambiente { Codigo = "LAB-02", Nombre = "Laboratorio de Cómputo 2", Ubicacion = "Piso 2 - Bloque B", IdTipo = tipoLab.IdTipo,     Estado = "A" },
                new Ambiente { Codigo = "SAL-01", Nombre = "Sala de Reuniones",        Ubicacion = "Piso 1 - Bloque C", IdTipo = tipoCom.IdTipo,     Estado = "A" }
            );
            await context.SaveChangesAsync();
        }

        // ── Llaves de prueba ─────────────────────────────────
        if (!context.Llaves.Any())
        {
            var oficina = context.Ambientes.First(a => a.Codigo == "A-101");
            var lab1    = context.Ambientes.First(a => a.Codigo == "LAB-01");
            var lab2    = context.Ambientes.First(a => a.Codigo == "LAB-02");
            var sala    = context.Ambientes.First(a => a.Codigo == "SAL-01");

            context.Llaves.AddRange(
                new Llave { Codigo = "LL-ADM-01", NumCopias = 2, IdAmbiente = oficina.IdAmbiente, EsMaestra = true,  Estado = "D", Observaciones = "Llave maestra - Administración" },
                new Llave { Codigo = "LL-LAB1-01", NumCopias = 1, IdAmbiente = lab1.IdAmbiente,   EsMaestra = false, Estado = "D", Observaciones = "Laboratorio 1 - copia A" },
                new Llave { Codigo = "LL-LAB1-02", NumCopias = 1, IdAmbiente = lab1.IdAmbiente,   EsMaestra = false, Estado = "P", Observaciones = "Laboratorio 1 - copia B (prestada)" },
                new Llave { Codigo = "LL-LAB2-01", NumCopias = 1, IdAmbiente = lab2.IdAmbiente,   EsMaestra = false, Estado = "D" },
                new Llave { Codigo = "LL-SAL-01",  NumCopias = 3, IdAmbiente = sala.IdAmbiente,   EsMaestra = false, Estado = "D", Observaciones = "Sala de reuniones" },
                new Llave { Codigo = "LL-INAC-01", NumCopias = 1, IdAmbiente = oficina.IdAmbiente, EsMaestra = false, Estado = "I", Observaciones = "Fuera de servicio" }
            );
            await context.SaveChangesAsync();
        }
    }

    private static async Task AsegurarRolesAsync(ApplicationDbContext context)
    {
        var descripciones = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [AppRoles.Admin] = "Acceso total al sistema. Gestiona usuarios, llaves y configuración.",
            [AppRoles.Operador] = "Gestiona préstamos, reservas, llaves y ambientes.",
            [AppRoles.Supervisor] = "Accede únicamente a los reportes del sistema."
        };

        var roles = await context.Roles.OrderBy(r => r.IdRol).ToListAsync();
        var usuarios = await context.Usuarios.ToListAsync();
        var rolPermisos = await context.RolPermisos.ToListAsync();

        foreach (var nombreRol in descripciones.Keys)
        {
            var grupo = roles
                .Where(r => AppRoles.Normalize(r.NombreRol).Equals(nombreRol, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (grupo.Count == 0)
            {
                var nuevoRol = new Rol
                {
                    NombreRol = nombreRol,
                    Descripcion = descripciones[nombreRol],
                    Estado = "A"
                };

                context.Roles.Add(nuevoRol);
                roles.Add(nuevoRol);
                continue;
            }

            var principal = grupo
                .FirstOrDefault(r => r.NombreRol.Equals(nombreRol, StringComparison.OrdinalIgnoreCase))
                ?? grupo.First();

            principal.NombreRol = nombreRol;
            principal.Descripcion = descripciones[nombreRol];
            principal.Estado = "A";

            foreach (var extra in grupo.Where(r => r.IdRol != principal.IdRol).ToList())
            {
                foreach (var usuario in usuarios.Where(u => u.IdRol == extra.IdRol))
                {
                    usuario.IdRol = principal.IdRol;
                }

                var permisosExtra = rolPermisos.Where(rp => rp.IdRol == extra.IdRol).ToList();
                foreach (var permiso in permisosExtra)
                {
                    var yaExiste = rolPermisos.Any(rp => rp.IdRol == principal.IdRol && rp.IdPermiso == permiso.IdPermiso);

                    if (!yaExiste)
                    {
                        var nuevoPermisoRol = new RolPermiso
                        {
                            IdRol = principal.IdRol,
                            IdPermiso = permiso.IdPermiso
                        };

                        context.RolPermisos.Add(nuevoPermisoRol);
                        rolPermisos.Add(nuevoPermisoRol);
                    }

                    context.RolPermisos.Remove(permiso);
                    rolPermisos.Remove(permiso);
                }

                context.Roles.Remove(extra);
                roles.Remove(extra);
            }
        }

        if (context.ChangeTracker.HasChanges())
        {
            await context.SaveChangesAsync();
        }
    }
}
