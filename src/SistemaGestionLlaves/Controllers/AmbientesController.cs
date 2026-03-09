using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SistemaGestionLlaves.Data;
using SistemaGestionLlaves.Models;
using SistemaGestionLlaves.Security;

namespace SistemaGestionLlaves.Controllers
{
    [Authorize(Roles = AppRoles.AdminOrOperador)]
    public class AmbientesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AmbientesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // LISTAR
        public async Task<IActionResult> Index(string? buscar)
        {
            var query = _context.Ambientes
                .AsNoTracking()
                .Include(a => a.TipoAmbiente)
                .Include(a => a.Llaves)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
            {
                buscar = buscar.Trim();
                query = query.Where(a =>
                    a.Codigo.Contains(buscar) ||
                    a.Nombre.Contains(buscar) ||
                    (a.Ubicacion != null && a.Ubicacion.Contains(buscar)) ||
                    a.TipoAmbiente.NombreTipo.Contains(buscar));
            }

            ViewData["Buscar"] = buscar ?? string.Empty;

            var ambientes = await query
                .OrderBy(a => a.Nombre)
                .ThenBy(a => a.Codigo)
                .ToListAsync();

            return View(ambientes);
        }

        public async Task<IActionResult> Details(int id)
        {
            var ambiente = await _context.Ambientes
                .AsNoTracking()
                .Include(a => a.TipoAmbiente)
                .Include(a => a.Llaves)
                .FirstOrDefaultAsync(a => a.IdAmbiente == id);

            if (ambiente == null)
                return NotFound();

            return View(ambiente);
        }

        // CREAR GET
        public async Task<IActionResult> Create()
        {
            await CargarTiposAmbienteAsync();
            return View();
        }


        // CREAR POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Ambiente ambiente)
        {
            if (ModelState.IsValid)
            {
                _context.Add(ambiente);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Ambiente creado correctamente.";
                return RedirectToAction(nameof(Index));
            }

            await CargarTiposAmbienteAsync(ambiente.IdTipo);
            return View(ambiente);
        }

        // EDITAR POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Ambiente ambiente)
        {
            if (id != ambiente.IdAmbiente)
                return NotFound();

            var ambienteDb = await _context.Ambientes
                .Include(a => a.Llaves)
                .FirstOrDefaultAsync(a => a.IdAmbiente == id);

            if (ambienteDb == null)
                return NotFound();

            if (!ModelState.IsValid)
            {
                await CargarTiposAmbienteAsync(ambiente.IdTipo);
                return View(ambiente);
            }

            ambienteDb.Codigo = (ambiente.Codigo ?? string.Empty).Trim();
            ambienteDb.Nombre = (ambiente.Nombre ?? string.Empty).Trim();
            ambienteDb.Ubicacion = string.IsNullOrWhiteSpace(ambiente.Ubicacion)
                ? null
                : ambiente.Ubicacion.Trim();
            ambienteDb.IdTipo = ambiente.IdTipo;

            var (estadoOk, mensajeEstado) = await SincronizarEstadoAmbienteConLlavesAsync(ambienteDb, ambiente.Estado);
            if (!estadoOk)
            {
                ModelState.AddModelError(string.Empty, mensajeEstado);
                await CargarTiposAmbienteAsync(ambiente.IdTipo);
                return View(ambiente);
            }

            try
            {
                await _context.SaveChangesAsync();
                TempData["Success"] = "Ambiente actualizado correctamente.";
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!_context.Ambientes.Any(e => e.IdAmbiente == ambiente.IdAmbiente))
                    return NotFound();

                throw;
            }

            return RedirectToAction(nameof(Index));
        }

        // EDITAR
        public async Task<IActionResult> Edit(int id)
        {
            var ambiente = await _context.Ambientes.FindAsync(id);
            if (ambiente == null)
                return NotFound();

            await CargarTiposAmbienteAsync(ambiente.IdTipo);
            return View(ambiente);
        }

        // CAMBIAR ESTADO (ACTIVAR / INACTIVAR)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(int id)
        {
            var ambiente = await _context.Ambientes
                .Include(a => a.Llaves)
                .FirstOrDefaultAsync(a => a.IdAmbiente == id);

            if (ambiente == null)
            {
                TempData["Error"] = "El ambiente no existe o fue eliminado por otro proceso.";
                return RedirectToAction(nameof(Index));
            }

            var estadoObjetivo = ambiente.Estado == "I" ? "A" : "I";
            var (exito, mensaje) = await SincronizarEstadoAmbienteConLlavesAsync(ambiente, estadoObjetivo);

            if (!exito)
            {
                TempData["Error"] = mensaje;
                return RedirectToAction(nameof(Index));
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = mensaje;

            return RedirectToAction(nameof(Index));
        }


        // DELETE GET
        public async Task<IActionResult> Delete(int id)
        {
            var ambiente = await _context.Ambientes
                .Include(a => a.TipoAmbiente)
                .FirstOrDefaultAsync(a => a.IdAmbiente == id);

            if (ambiente == null)
                return NotFound();

            return View(ambiente);
        }

        // DELETE POST
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var tieneLlaves = _context.Llaves.Any(l => l.IdAmbiente == id);

            if (tieneLlaves)
            {
                ModelState.AddModelError("", "No se puede eliminar el ambiente porque tiene llaves asociadas.");
                var ambiente = await _context.Ambientes
                    .Include(a => a.TipoAmbiente)
                    .FirstOrDefaultAsync(a => a.IdAmbiente == id);

                if (ambiente == null)
                    return RedirectToAction(nameof(Index));

                return View("Delete", ambiente);
            }

            var ambienteEliminar = await _context.Ambientes.FindAsync(id);

            if (ambienteEliminar != null)
            {
                _context.Ambientes.Remove(ambienteEliminar);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Ambiente eliminado correctamente.";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task CargarTiposAmbienteAsync(int? seleccionado = null)
        {
            ViewBag.Tipos = new SelectList(
                await _context.TiposAmbiente
                    .AsNoTracking()
                    .OrderBy(t => t.NombreTipo)
                    .ToListAsync(),
                "IdTipo",
                "NombreTipo",
                seleccionado);
        }

        private async Task<(bool Exito, string Mensaje)> SincronizarEstadoAmbienteConLlavesAsync(Ambiente ambiente, string? estadoObjetivo)
        {
            var estadoDestino = (estadoObjetivo ?? string.Empty).Trim().ToUpperInvariant();
            if (estadoDestino != "A" && estadoDestino != "I")
            {
                return (false, "Estado de ambiente inválido.");
            }

            if (ambiente.Estado == estadoDestino)
            {
                return (true, "No hubo cambios de estado.");
            }

            if (estadoDestino == "I")
            {
                var llaveIds = ambiente.Llaves.Select(l => l.IdLlave).ToList();

                var llavesEnUso = ambiente.Llaves.Any(l => l.Estado == "P" || l.Estado == "R");

                if (!llavesEnUso && llaveIds.Count > 0)
                {
                    var tienePrestamoActivo = await _context.Prestamos
                        .AsNoTracking()
                        .AnyAsync(p => llaveIds.Contains(p.IdLlave) && p.Estado == "A");

                    var tieneReservaPendiente = await _context.Reservas
                        .AsNoTracking()
                        .AnyAsync(r => llaveIds.Contains(r.IdLlave) && (r.Estado == "P" || r.Estado == "C"));

                    llavesEnUso = tienePrestamoActivo || tieneReservaPendiente;
                }

                if (llavesEnUso)
                {
                    return (false, "No se puede inactivar el ambiente: tiene llaves prestadas o reservadas.");
                }

                ambiente.Estado = "I";

                foreach (var llave in ambiente.Llaves)
                {
                    llave.Estado = "I";
                }

                return (true, "Ambiente inactivado y llaves asociadas inactivadas.");
            }

            ambiente.Estado = "A";

            foreach (var llave in ambiente.Llaves.Where(l => l.Estado == "I"))
            {
                llave.Estado = "D";
            }

            return (true, "Ambiente activado y llaves inactivas asociadas activadas.");
        }


    }

    
}
