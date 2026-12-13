using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Application.Models;
using Application.Security;
using Application.Interfaces;
using Domain.Entities;
using Domain.Interfaces;

namespace Application.Services;
// Maneja la autenticación: login con validación de credenciales, registro y recuperación de contraseña
public class AuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly IEmailService _emailService;
    private readonly IPasswordHasher _passwordHasher;
    private readonly FrontendSettings _frontendSettings;

    private static readonly TimeSpan ResetTokenLifetime = TimeSpan.FromMinutes(30);

    public AuthService(
        IUserRepository userRepository,
        IJwtTokenGenerator jwtTokenGenerator,
        IEmailService emailService,
        IPasswordHasher passwordHasher,
        FrontendSettings frontendSettings)
    {
        _userRepository = userRepository;
        _jwtTokenGenerator = jwtTokenGenerator;
        _emailService = emailService;
        _passwordHasher = passwordHasher;
        _frontendSettings = frontendSettings;
    }

    // Valida las credenciales del usuario y genera un token JWT si son correctas
    public AuthResponseDto Login(LoginRequest request)
    {
        // Normalizamos el email (minúsculas y sin espacios) para que la búsqueda sea consistente
        var email = request.Email.Trim().ToLowerInvariant();

        // Buscamos al usuario por su email
        var user = _userRepository.GetByEmail(email);

        // Validamos existencia, si está activo y que el hash de la contraseña coincida
        // Un único mensaje genérico evita revelar de donde proviene el fallo 
        if (user == null || !user.Active || !_passwordHasher.Verify(request.Password, user.Password))
        {
            // Capturado por el Global Exception Handling
            throw new UnauthorizedAccessException("Credenciales inválidas.");
        }

        return _jwtTokenGenerator.GenerateToken(user);
    }

    // Registra un nuevo cliente en el sistema realizando validaciones de formato y hasheando su clave
    public AuthResponseDto Register(RegisterRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        // Validación de formato de email mediante expresión regular
        var emailRegex = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
        if (!Regex.IsMatch(email, emailRegex))
        {
            throw new ArgumentException("El formato del correo electrónico no es válido.");
        }

        // Validación de existencia previa en la base de datos
        var existingUser = _userRepository.GetByEmail(email);
        if (existingUser != null)
        {
            throw new ArgumentException("El email ya se encuentra registrado.");
        }

        // Validaciones estrictas de seguridad para la contraseña
        var password = request.Password ?? string.Empty;
        if (password.Length < 8 || !Regex.IsMatch(password, "[A-Z]") || !Regex.IsMatch(password, "[0-9]"))
        {
            throw new ArgumentException("La contraseña debe tener al menos 8 caracteres, una mayúscula y un número.");
        }

        // Hasheamos la contraseña antes de crear la entidad y persistirla
        var passwordHash = _passwordHasher.Hash(password);
        var client = new Client(email, passwordHash);

        // Agregamos el cliente al repositorio y persistimos los cambios
        _userRepository.Add(client);
        // Autenticamos automáticamente al usuario recién registrado devolviéndole su token
        return _jwtTokenGenerator.GenerateToken(client);
    }

    // Genera un enlace de un solo uso para restablecer la contraseña y lo envía por correo si el usuario existe y está activo
    public async Task ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        var email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
        var user = _userRepository.GetByEmail(email);

        if (user != null && user.Active)
        {
            var token = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

            user.SetResetToken(HashToken(token), DateTime.UtcNow.Add(ResetTokenLifetime));
            _userRepository.Update(user);
            _userRepository.SaveChanges();

            var link = $"{_frontendSettings.BaseUrl.TrimEnd('/')}/reset-password" +
                $"?email={Uri.EscapeDataString(user.Email)}&token={token}";

            var subject = "Restablecer contraseña - CellphoneStore";
            var body =
                $"Hola,\n\n" +
                $"Solicitaste restablecer tu contraseña en CellphoneStore.\n" +
                $"Para elegir una contraseña nueva entrá a este enlace (vence en {ResetTokenLifetime.TotalMinutes} minutos):\n\n" +
                $"{link}\n\n" +
                $"Si no realizaste esta solicitud, ignorá este correo. Tu contraseña actual sigue siendo válida.";

            await _emailService.SendAsync(user.Email, subject, body);
        }
    }

    public void ResetPassword(ResetPasswordRequest request)
    {
        var email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
        var token = request.Token ?? string.Empty;
        var user = _userRepository.GetByEmail(email);

        if (user == null || !user.Active || !IsValidResetToken(user, token))
            throw new ArgumentException("El enlace es inválido o expiró. Pedí uno nuevo.");

        var newPassword = request.NewPassword ?? string.Empty;
        if (newPassword.Length < 8 || !Regex.IsMatch(newPassword, "[A-Z]") || !Regex.IsMatch(newPassword, "[0-9]"))
            throw new ArgumentException("La nueva contraseña debe tener al menos 8 caracteres, una mayúscula y un número.");

        user.ChangePassword(_passwordHasher.Hash(newPassword));
        _userRepository.Update(user);
        _userRepository.SaveChanges();
    }

    private static bool IsValidResetToken(User user, string token)
    {
        if (string.IsNullOrEmpty(token) || user.ResetTokenHash == null || user.ResetTokenExpiresAt == null)
            return false;

        if (user.ResetTokenExpiresAt.Value < DateTime.UtcNow)
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(HashToken(token)),
            Encoding.UTF8.GetBytes(user.ResetTokenHash));
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}