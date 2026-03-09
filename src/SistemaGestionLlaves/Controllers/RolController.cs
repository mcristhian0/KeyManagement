using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaGestionLlaves.Data;
using SistemaGestionLlaves.Models;
using SistemaGestionLlaves.Security;

namespace SistemaGestionLlaves.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class RolController : Controller
{
    private readonly ApplicationDbContext _context;

    public RolController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        return View(await _context.Roles.ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var rol = await _context.Roles.FirstOrDefaultAsync(r => r.IdRol == id);
        if (rol == null) return NotFound();

        return View(rol);
    }

    public IActionResult Create()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("NombreRol,Descripcion,Estado")] Rol rol)
    {
        if (ModelState.IsValid)
        {
            _context.Add(rol);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        return View(rol);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var rol = await _context.Roles.FindAsync(id);
        if (rol == null) return NotFound();
        return View(rol);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("IdRol,NombreRol,Descripcion,Estado")] Rol rol)
    {
        if (id != rol.IdRol) return NotFound();

        if (ModelState.IsValid)
        {
            try
            {
                _context.Update(rol);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!_context.Roles.Any(e => e.IdRol == rol.IdRol)) return NotFound();
                throw;
            }
            return RedirectToAction(nameof(Index));
        }
        return View(rol);
    }

    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var rol = await _context.Roles.FirstOrDefaultAsync(r => r.IdRol == id);
        if (rol == null) return NotFound();
        return View(rol);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var rol = await _context.Roles.FindAsync(id);
        if (rol != null)
        {
            _context.Roles.Remove(rol);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }
}
