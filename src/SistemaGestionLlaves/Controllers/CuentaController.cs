using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaGestionLlaves.Data;
using SistemaGestionLlaves.Models;
using SistemaGestionLlaves.Security;
using System.Security.Claims;

namespace SistemaGestionLlaves.Controllers;

/// <summary>
/// Controlador responsable de la autenticación de usuarios.
/// Marcado con [AllowAnonymous] para que el filtro global no bloquee el acceso al Login.
/// </summary>
[AllowAnonymous]
public class CuentaController : Controller
{
    private readonly ApplicationDbContext _context;

    public CuentaController(ApplicationDbContext context)
    {
        _context = context;
    }

    // -------------------------------------------------------
    // GET /Cuenta/Login
    // -------------------------------------------------------
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        // Si ya está autenticado, redirigir directamente al Dashboard
        if (User.Identity is { IsAuthenticated: true })
            return RedirectToLocal(returnUrl);

        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    // -------------------------------------------------------
    // POST /Cuenta/Login
    // -------------------------------------------------------
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string username, string password, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            await RegistrarIntentoAccesoAsync(username, false);
            ViewBag.Error = "Debe ingresar usuario y contraseña.";
            return View();
        }

        // Buscar usuario activo con su Rol y Persona
        var usuario = await _context.Usuarios
            .Include(u => u.Rol)
            .Include(u => u.Persona)
            .FirstOrDefaultAsync(u => u.NombreUsuario == username && u.Estado == "A");

        bool passwordValida = false;

        if (usuario != null)
        {
            try
            {
                passwordValida = BCrypt.Net.BCrypt.Verify(password, usuario.PasswordHash);
            }
            catch (BCrypt.Net.SaltParseException)
            {
                passwordValida = false;
            }
        }

        // Mensaje genérico para no revelar si el usuario existe
        if (usuario == null || !passwordValida)
        {
            await RegistrarIntentoAccesoAsync(username, false);
            ViewBag.Error = "Usuario o contraseña incorrectos.";
            return View();
        }

        // Crear claims para la sesión
        var rolAplicacion = AppRoles.Normalize(usuario.Rol.Nombre);
        if (string.IsNullOrWhiteSpace(rolAplicacion))
        {
            await RegistrarIntentoAccesoAsync(username, false);
            ViewBag.Error = "El usuario no tiene un rol válido configurado.";
            return View();
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.IdUsuario.ToString()),
            new(ClaimTypes.Name,           usuario.NombreUsuario),
            new(ClaimTypes.Role,           rolAplicacion),
            new("RolOriginal",            usuario.Rol.Nombre),
            new("NombreCompleto",          $"{usuario.Persona.Nombres} {usuario.Persona.Apellidos}"),
            new("IdPersona",               usuario.IdPersona.ToString())
        };

        var identidad = new ClaimsIdentity(claims, "CookieAuth");
        await HttpContext.SignInAsync("CookieAuth", new ClaimsPrincipal(identidad));

        await RegistrarIntentoAccesoAsync(usuario.NombreUsuario, true);
        await RegistrarAuditoriaSeguridadAsync("LOGIN", usuario.IdUsuario, usuario.NombreUsuario, true);

        return RedirectToLocal(returnUrl);
    }

    // -------------------------------------------------------
    // GET /Cuenta/Logout
    // -------------------------------------------------------
    public async Task<IActionResult> Logout()
    {
        var idUsuario = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : (int?)null;
        var nombreUsuario = User.Identity?.Name ?? "desconocido";

        await RegistrarAuditoriaSeguridadAsync("LOGOUT", idUsuario, nombreUsuario, true);
        await HttpContext.SignOutAsync("CookieAuth");
        return RedirectToAction("Login", "Cuenta");
    }

    // -------------------------------------------------------
    // GET /Cuenta/Denegado
    // -------------------------------------------------------
    public IActionResult Denegado() => View();

    // -------------------------------------------------------
    // Helpers
    // -------------------------------------------------------
    private IActionResult RedirectToLocal(string? returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Home");
    }

    private async Task RegistrarIntentoAccesoAsync(string? username, bool exitoso)
    {
        try
        {
            _context.IntentosAcceso.Add(new IntentoAcceso
            {
                NombreUsuario = string.IsNullOrWhiteSpace(username) ? "(sin usuario)" : username.Trim(),
                FechaHora = DateTime.UtcNow,
                Ip = ObtenerIpCliente(),
                Exitoso = exitoso
            });

            await _context.SaveChangesAsync();
        }
        catch
        {
            // Evita que una falla en trazabilidad bloquee el flujo de autenticación.
        }
    }

    private async Task RegistrarAuditoriaSeguridadAsync(string operacion, int? idUsuario, string? username, bool exito)
    {
        try
        {
            _context.Auditorias.Add(new Auditoria
            {
                TablaAfectada = "Usuario",
                Operacion = operacion,
                IdRegistro = null,
                IdUsuario = idUsuario,
                FechaHora = DateTime.UtcNow,
                DatosNuevos = $"{{\"usuario\":\"{(username ?? "desconocido")}\",\"resultado\":\"{(exito ? "OK" : "FAIL")}\"}}"
            });

            await _context.SaveChangesAsync();
        }
        catch
        {
            // Evita que una falla en trazabilidad bloquee el flujo de autenticación.
        }
    }

    private string? ObtenerIpCliente()
    {
        var forwarded = Request.Headers["X-Forwarded-For"].ToString();
        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            var partes = forwarded.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (partes.Length > 0)
                return partes[0];
        }

        return HttpContext.Connection.RemoteIpAddress?.ToString();
    }
}
