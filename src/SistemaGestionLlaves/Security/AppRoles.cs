namespace SistemaGestionLlaves.Security;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Operador = "Operador";
    public const string Supervisor = "Supervisor";

    public const string AdminOrOperador = Admin + "," + Operador;
    public const string AdminOrSupervisor = Admin + "," + Supervisor;
    public const string Todos = Admin + "," + Operador + "," + Supervisor;

    public static string Normalize(string? roleName)
    {
        var value = (roleName ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        if (value.Equals("admin", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("administrador", StringComparison.OrdinalIgnoreCase))
        {
            return Admin;
        }

        if (value.Equals("operador", StringComparison.OrdinalIgnoreCase))
        {
            return Operador;
        }

        if (value.Equals("supervisor", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("consultor", StringComparison.OrdinalIgnoreCase))
        {
            return Supervisor;
        }

        return string.Empty;
    }
}
