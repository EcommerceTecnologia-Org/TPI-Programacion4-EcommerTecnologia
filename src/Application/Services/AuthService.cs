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

    public AuthService(
        IUserRepository userRepository,
        IJwtTokenGenerator jwtTokenGenerator,
        IEmailService emailService,
        IPasswordHasher passwordHasher)
    {
        _userRepository = userRepository;
        _jwtTokenGenerator = jwtTokenGenerator;
        _emailService = emailService;
        _passwordHasher = passwordHasher;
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

    // Genera una contraseña temporal, la guarda hasheada y la envía por correo si el usuario existe y está activo
    public async Task ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = _userRepository.GetByEmail(email);

        if (user != null && user.Active)
        {
            var temporaryPassword = GenerateTemporaryPassword();
            var passwordHash = _passwordHasher.Hash(temporaryPassword);

            user.ChangePassword(passwordHash);
            _userRepository.Update(user);
            _userRepository.SaveChanges();

            var subject = "Contraseña temporal - CellphoneStore";
            var body =
                $"Hola,\n\n" +
                $"Solicitaste recuperar tu contraseña en CellphoneStore.\n" +
                $"Tu contraseña temporal es: {temporaryPassword}\n\n" +
                $"Iniciá sesión con esta clave y te recomendamos cambiarla por una nueva lo antes posible.\n" +
                $"Si no realizaste esta solicitud, ignorá este correo.";

            await _emailService.SendAsync(user.Email, subject, body);
        }
    }
    // Genera una contraseña temporal aleatoria segura que cumple con las reglas mínimas de formato (mayúscula, minúscula y número)
    private static string GenerateTemporaryPassword(int length = 10)
    {
        // Se omiten caracteres ambiguos (como 0, O, 1, l, I) para facilitar su lectura al copiarla desde el correo
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnpqrstuvwxyz";
        const string digits = "23456789";
        const string all = upper + lower + digits;

        var chars = new char[length];
        // Garantizamos al menos una mayúscula, una minúscula y un dígito usando un generador criptográficamente seguro
        chars[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];

        // Completamos el resto de la contraseña con caracteres aleatorios del conjunto combinado
        for (int i = 3; i < length; i++)
        {
            chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        }

        // Mezclamos los caracteres para que no queden siempre en las primeras posiciones
        RandomNumberGenerator.Shuffle(chars);
        // Convertimos el arreglo de caracteres en la contraseña final en texto plano
        return new string(chars);
    }
}