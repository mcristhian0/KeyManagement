using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SistemaGestionLlaves.Data;
using SistemaGestionLlaves.Models;
using SistemaGestionLlaves.Security;

namespace SistemaGestionLlaves.Controllers;

/// <summary>
/// Controlador MVC para las vistas de gestión de Llaves.
/// Rutas: /Llaves
/// </summary>
[Authorize(Roles = AppRoles.AdminOrOperador)]
public class LlavesViewController : Controller
{
    private readonly ApplicationDbContext _context;

    public LlavesViewController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: Llaves
    public async Task<IActionResult> Index(string? busqueda, string? estado, int? idAmbiente)
    {
        var query = _context.Llaves
            .Include(l => l.Ambiente)
            .AsQueryable();

        if (idAmbiente.HasValue)
            query = query.Where(l => l.IdAmbiente == idAmbiente.Value);

        if (!string.IsNullOrWhiteSpace(estado))
            query = query.Where(l => l.Estado == estado);

        if (!string.IsNullOrWhiteSpace(busqueda))
            query = query.Where(l =>
                l.Codigo.Contains(busqueda) ||
                l.Ambiente.Nombre.Contains(busqueda));

        ViewData["busqueda"] = busqueda;
        ViewData["estado"] = estado;
        ViewData["idAmbiente"] = idAmbiente;

        var llaves = await query
            .OrderBy(l => l.Ambiente.Nombre)
            .ThenBy(l => l.Codigo)
            .ToListAsync();

        return View(llaves);
    }

    // GET: Llaves/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var llave = await _context.Llaves
            .Include(l => l.Ambiente).ThenInclude(a => a.TipoAmbiente)
            .Include(l => l.PersonasAutorizadas).ThenInclude(pa => pa.Persona)
            .FirstOrDefaultAsync(l => l.IdLlave == id);

        if (llave == null) return NotFound();

        return View(llave);
    }

    // GET: Llaves/Create
    public IActionResult Create()
    {
        return View();
    }

    // GET: Llaves/BuscarAmbientes?q=...
    [HttpGet]
    public async Task<IActionResult> BuscarAmbientes(string? q, int take = 15)
    {
        q = q?.Trim();
        if (string.IsNullOrWhiteSpace(q) || q.Length < 2)
            return Ok(Array.Empty<object>());

        take = Math.Clamp(take, 1, 30);
        var pattern = $"%{q}%";
        var normalizedTerm = NormalizarTextoBusqueda(q);

        var ambientes = await _context.Ambientes
            .AsNoTracking()
            .Where(a => a.Estado == "A" &&
                        (EF.Functions.ILike(a.Nombre, pattern) ||
                         EF.Functions.ILike(a.Codigo, pattern) ||
                         a.Codigo.ToLower().Contains(normalizedTerm) ||
                         a.Nombre.ToLower()
                             .Replace("á", "a")
                             .Replace("é", "e")
                             .Replace("í", "i")
                             .Replace("ó", "o")
                             .Replace("ú", "u")
                             .Replace("ü", "u")
                             .Replace("ñ", "n")
                             .Contains(normalizedTerm) ||
                         (a.Ubicacion != null &&
                            (EF.Functions.ILike(a.Ubicacion, pattern) ||
                             a.Ubicacion.ToLower()
                                 .Replace("á", "a")
                                 .Replace("é", "e")
                                 .Replace("í", "i")
                                 .Replace("ó", "o")
                                 .Replace("ú", "u")
                                 .Replace("ü", "u")
                                 .Replace("ñ", "n")
                                 .Contains(normalizedTerm)))))
            .OrderBy(a => a.Nombre)
            .ThenBy(a => a.Codigo)
            .Take(take)
            .Select(a => new
            {
                id = a.IdAmbiente,
                texto = $"{a.Nombre} ({a.Codigo})"
            })
            .ToListAsync();

        return Ok(ambientes);
    }

    private static string NormalizarTextoBusqueda(string texto)
    {
        return (texto ?? string.Empty)
            .Trim()
            .ToLowerInvariant()
            .Replace("á", "a")
            .Replace("é", "e")
            .Replace("í", "i")
            .Replace("ó", "o")
            .Replace("ú", "u")
            .Replace("ü", "u")
            .Replace("ñ", "n");
    }

    // POST: Llaves/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Codigo,NumCopias,IdAmbiente,EsMaestra,Observaciones")] Llave llave)
    {
        var codigoNormalizado = (llave.Codigo ?? string.Empty).Trim().ToUpperInvariant();

        if (llave.IdAmbiente <= 0 || !await _context.Ambientes.AnyAsync(a => a.IdAmbiente == llave.IdAmbiente && a.Estado == "A"))
            ModelState.AddModelError(nameof(Llave.IdAmbiente), "Debe seleccionar un ambiente válido.");

        // Verificar código único
        if (await _context.Llaves.AnyAsync(l => l.Codigo == codigoNormalizado))
            ModelState.AddModelError("Codigo", "Ya existe una llave con este código.");

        if (ModelState.IsValid)
        {
            llave.Codigo = codigoNormalizado;
            llave.Observaciones = string.IsNullOrWhiteSpace(llave.Observaciones)
                ? null
                : llave.Observaciones.Trim();
            llave.Estado = "D"; // Disponible por defecto
            _context.Add(llave);
            await _context.SaveChangesAsync();
            TempData["Success"] = $"Llave '{llave.Codigo}' creada exitosamente.";
            return RedirectToAction(nameof(Index));
        }

        ViewData["AmbienteSeleccionadoTexto"] = await ObtenerTextoAmbienteAsync(llave.IdAmbiente);
        return View(llave);
    }

    // GET: Llaves/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var llave = await _context.Llaves.FindAsync(id);
        if (llave == null) return NotFound();

        // Solo se pueden editar llaves no prestadas
        if (llave.Estado == "P")
        {
            TempData["Error"] = "No se puede editar una llave que está actualmente prestada.";
            return RedirectToAction(nameof(Index));
        }

        ViewData["IdAmbiente"] = new SelectList(
            _context.Ambientes.Where(a => a.Estado == "A").OrderBy(a => a.Nombre),
            "IdAmbiente", "Nombre", llave.IdAmbiente);
        return View(llave);
    }

    // POST: Llaves/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("IdLlave,Codigo,NumCopias,IdAmbiente,EsMaestra,Observaciones,Estado")] Llave llave)
    {
        if (id != llave.IdLlave) return NotFound();

        // Verificar código único excluyendo la llave actual
        if (await _context.Llaves.AnyAsync(l => l.Codigo == llave.Codigo.ToUpper() && l.IdLlave != id))
            ModelState.AddModelError("Codigo", "Ya existe otra llave con este código.");

        if (ModelState.IsValid)
        {
            try
            {
                llave.Codigo = llave.Codigo.Trim().ToUpper();
                _context.Update(llave);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Llave '{llave.Codigo}' actualizada exitosamente.";
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!_context.Llaves.Any(l => l.IdLlave == llave.IdLlave))
                    return NotFound();
                throw;
            }
            return RedirectToAction(nameof(Index));
        }

        ViewData["IdAmbiente"] = new SelectList(
            _context.Ambientes.Where(a => a.Estado == "A").OrderBy(a => a.Nombre),
            "IdAmbiente", "Nombre", llave.IdAmbiente);
        return View(llave);
    }

    // POST: Llaves/CambiarEstado/5  (toggle activo/inactivo)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarEstado(int id)
    {
        var llave = await _context.Llaves.FindAsync(id);
        if (llave == null) return NotFound();

        if (llave.Estado == "P")
        {
            TempData["Error"] = "No se puede cambiar el estado de una llave prestada.";
            return RedirectToAction(nameof(Index));
        }

        if (llave.Estado == "I")
        {
            llave.Estado = "D";
            TempData["Success"] = $"Llave '{llave.Codigo}' reactivada.";
        }
        else
        {
            bool tienePrestamo = await _context.Prestamos.AnyAsync(p => p.IdLlave == id && p.Estado == "A");
            bool tieneReserva = await _context.Reservas.AnyAsync(r => r.IdLlave == id && (r.Estado == "P" || r.Estado == "C"));

            if (tienePrestamo || tieneReserva)
            {
                TempData["Error"] = "No se puede inactivar: la llave tiene préstamos activos o reservas pendientes.";
                return RedirectToAction(nameof(Index));
            }

            llave.Estado = "I";
            TempData["Success"] = $"Llave '{llave.Codigo}' inactivada.";
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private async Task<string> ObtenerTextoAmbienteAsync(int idAmbiente)
    {
        if (idAmbiente <= 0)
            return string.Empty;

        return await _context.Ambientes
            .AsNoTracking()
            .Where(a => a.IdAmbiente == idAmbiente)
            .Select(a => $"{a.Nombre} ({a.Codigo})")
            .FirstOrDefaultAsync() ?? string.Empty;
    }
}
