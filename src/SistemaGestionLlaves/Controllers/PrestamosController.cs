using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaGestionLlaves.Data;
using SistemaGestionLlaves.Security;

namespace SistemaGestionLlaves.Controllers;

/// <summary>
/// Controlador MVC para las vistas de Préstamos.
/// Rutas: /Prestamos
/// </summary>
[Authorize(Roles = AppRoles.AdminOrOperador)]
public class PrestamosController : Controller
{
    private readonly ApplicationDbContext _context;

    public PrestamosController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: /PrestamosView
    public IActionResult Index() => View();

    // GET: /PrestamosView/Crear
    public IActionResult Crear()
    {
        return View();
    }

    // GET: /Prestamos/BuscarPersonas?q=...
    [HttpGet]
    public async Task<IActionResult> BuscarPersonas(string? q, int take = 15)
    {
        q = q?.Trim();
        if (string.IsNullOrWhiteSpace(q) || q.Length < 2)
            return Ok(Array.Empty<object>());

        take = Math.Clamp(take, 1, 30);

        var personas = await _context.Personas
            .AsNoTracking()
            .Where(p => p.Estado == "A" &&
                        (p.Nombres.Contains(q) ||
                         p.Apellidos.Contains(q) ||
                         p.Ci.Contains(q)))
            .OrderBy(p => p.Apellidos)
            .ThenBy(p => p.Nombres)
            .Take(take)
            .Select(p => new
            {
                id = p.IdPersona,
                texto = p.Apellidos + ", " + p.Nombres + " (" + p.Ci + ")"
            })
            .ToListAsync();

        return Ok(personas);
    }

    // GET: /Prestamos/BuscarLlaves?q=...
    [HttpGet]
    public async Task<IActionResult> BuscarLlaves(string? q, int take = 15)
    {
        q = q?.Trim();
        if (string.IsNullOrWhiteSpace(q) || q.Length < 2)
            return Ok(Array.Empty<object>());

        take = Math.Clamp(take, 1, 30);
        var pattern = $"%{q}%";
        var normalizedTerm = NormalizarTextoBusqueda(q);

        var llaves = await _context.Llaves
            .AsNoTracking()
            .Include(l => l.Ambiente)
            .Where(l => (l.Estado == "D" || l.Estado == "R") &&
                        (EF.Functions.ILike(l.Codigo, pattern) ||
                         l.Codigo.ToLower().Contains(normalizedTerm) ||
                         (l.Ambiente != null &&
                            (EF.Functions.ILike(l.Ambiente.Codigo, pattern) ||
                             EF.Functions.ILike(l.Ambiente.Nombre, pattern) ||
                             l.Ambiente.Codigo.ToLower().Contains(normalizedTerm) ||
                             l.Ambiente.Nombre.ToLower()
                                 .Replace("á", "a")
                                 .Replace("é", "e")
                                 .Replace("í", "i")
                                 .Replace("ó", "o")
                                 .Replace("ú", "u")
                                 .Replace("ü", "u")
                                 .Replace("ñ", "n")
                                 .Contains(normalizedTerm)))))
            .OrderBy(l => l.Codigo)
            .Take(take)
            .Select(l => new
            {
                id = l.IdLlave,
                texto = l.Codigo + " — " + (l.Ambiente != null ? l.Ambiente.Nombre : "Sin ambiente")
            })
            .ToListAsync();

        return Ok(llaves);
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
}
