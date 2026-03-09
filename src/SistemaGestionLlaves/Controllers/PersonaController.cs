using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaGestionLlaves.Data;
using SistemaGestionLlaves.Models;
using SistemaGestionLlaves.Security;

namespace SistemaGestionLlaves.Controllers
{
    [Authorize(Roles = AppRoles.Admin)]
    public class PersonaController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PersonaController(ApplicationDbContext context)
        {
            _context = context;
        }

        // ==========================
        // LISTAR
        // ==========================
        public async Task<IActionResult> Index(string buscar)
        {
            var personas = _context.Personas
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrEmpty(buscar))
            {
                personas = personas.Where(p =>
                    p.Nombres.Contains(buscar) ||
                    p.Apellidos.Contains(buscar) ||
                    p.Ci.Contains(buscar));
            }

            ViewData["Buscar"] = buscar;

            return View(await personas
                .OrderBy(p => p.Apellidos)
                .ThenBy(p => p.Nombres)
                .ToListAsync());
        }

        // ==========================
        // DETALLE
        // ==========================
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var persona = await _context.Personas
                .FirstOrDefaultAsync(m => m.IdPersona == id);

            if (persona == null) return NotFound();

            return View(persona);
        }

        // ==========================
        // CREAR (GET)
        // ==========================
        public IActionResult Create()
        {
            return View();
        }

        // ==========================
        // CREAR (POST)
        // ==========================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Persona persona)
        {
            if (ModelState.IsValid)
            {
                persona.Estado = "A";
                _context.Add(persona);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(persona);
        }

        // ==========================
        // EDITAR (GET)
        // ==========================
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var persona = await _context.Personas.FindAsync(id);
            if (persona == null) return NotFound();

            return View(persona);
        }

        // ==========================
        // EDITAR (POST)
        // ==========================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Persona persona)
        {
            if (id != persona.IdPersona) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(persona);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!_context.Personas.Any(e => e.IdPersona == persona.IdPersona))
                        return NotFound();
                    else
                        throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(persona);
        }

        // ==========================
        // CAMBIAR ESTADO (POST)
        // ==========================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(int id)
        {
            var (exito, mensaje) = await ToggleEstadoPersonaAsync(id);

            TempData[exito ? "Success" : "Error"] = mensaje;
            return RedirectToAction(nameof(Index));
        }

        // ==========================
        // ELIMINAR (GET)
        // La eliminación física está deshabilitada por regla de negocio.
        // ==========================
        public IActionResult Delete(int? id)
        {
            TempData["Error"] = "La eliminación de personas está deshabilitada. Use activar/inactivar.";
            return RedirectToAction(nameof(Index));
        }

        // ==========================
        // ELIMINAR (POST)
        // Mantiene compatibilidad con rutas previas: ahora solo cambia estado.
        // ==========================
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var (exito, mensaje) = await ToggleEstadoPersonaAsync(id);

            TempData[exito ? "Success" : "Error"] = mensaje;
            return RedirectToAction(nameof(Index));
        }

        private async Task<(bool Exito, string Mensaje)> ToggleEstadoPersonaAsync(int idPersona)
        {
            var persona = await _context.Personas.FindAsync(idPersona);
            if (persona == null)
            {
                return (false, "La persona no existe o fue eliminada por otro proceso.");
            }

            if (persona.Estado == "I")
            {
                persona.Estado = "A";
                await _context.SaveChangesAsync();
                return (true, $"Persona '{persona.NombreCompleto}' activada.");
            }

            var tienePrestamoActivo = await _context.Prestamos
                .AsNoTracking()
                .AnyAsync(p => p.IdPersona == idPersona && p.Estado == "A");

            var tieneReservaPendiente = await _context.Reservas
                .AsNoTracking()
                .AnyAsync(r => r.IdPersona == idPersona && (r.Estado == "P" || r.Estado == "C"));

            if (tienePrestamoActivo || tieneReservaPendiente)
            {
                return (false, "No se puede inactivar: la persona tiene préstamos activos o reservas pendientes.");
            }

            persona.Estado = "I";
            await _context.SaveChangesAsync();

            return (true, $"Persona '{persona.NombreCompleto}' inactivada.");
        }
    }
}