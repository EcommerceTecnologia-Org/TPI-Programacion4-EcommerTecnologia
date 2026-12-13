namespace Domain.Entities;

public abstract class User
{
    public int Id { get; protected set; }
    public string Email { get; protected set; } = string.Empty;
    public string Password { get; protected set; } = string.Empty;
    public bool Active { get; protected set; } = true;
    public string? ResetTokenHash { get; protected set; }
    public DateTime? ResetTokenExpiresAt { get; protected set; }

    // Constructor protegido requerido por Entity Framework Core y clases hijas
    protected User() { }

    // Constructor que asegura que no se pueda instanciar un usuario con datos vacíos
    protected User(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("El email es requerido.");

        if (string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("La contraseña es requerida.");

        Email = email;
        Password = password;
        Active = true;
    }

    // Métodos para modificar estado de forma controlada 
    public void Desactivate() => Active = false;
    public void Activate() => Active = true;

    // Método público para cambiar la contraseña desde el dominio
    public void ChangePassword(string newPasswordHash)
    {
        if (string.IsNullOrWhiteSpace(newPasswordHash))
            throw new ArgumentException("La contraseña no puede estar vacía.", nameof(newPasswordHash));

        Password = newPasswordHash;
        ClearResetToken();
    }

    public void SetResetToken(string tokenHash, DateTime expiresAt)
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new ArgumentException("El token no puede estar vacío.", nameof(tokenHash));

        ResetTokenHash = tokenHash;
        ResetTokenExpiresAt = expiresAt;
    }

    public void ClearResetToken()
    {
        ResetTokenHash = null;
        ResetTokenExpiresAt = null;
    }
}