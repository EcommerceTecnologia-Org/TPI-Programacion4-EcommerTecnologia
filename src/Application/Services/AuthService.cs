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

    public AuthService(
        IUserRepository userRepository,
        IJwtTokenGenerator jwtTokenGenerator,
        IEmailService emailService)
    {
        _userRepository = userRepository;
        _jwtTokenGenerator = jwtTokenGenerator;
        _emailService = emailService;
    }

    // Valida las credenciales del usuario y genera un token JWT si son correctas
    public AuthResponseDto Login(LoginRequest request)
    {
        // Normalizamos el email (minúsculas y sin espacios) para que la búsqueda sea consistente
        var email = request.Email.Trim().ToLowerInvariant();

        // Buscamos al usuario por su email
        var user = _userRepository.GetByEmail(email);
        
        // Validamos existencia, si está activo y si la contraseña coincide
        // Un único mensaje genérico evita revelar si falló el email, 
        // la contraseña o si el usuario está inactivo
        if (user == null || !user.Active || user.Password != request.Password)
        {
            // Capturado por el Global Exception Handling
            throw new UnauthorizedAccessException("Credenciales inválidas.");
        }

        return _jwtTokenGenerator.GenerateToken(user);
    }

    // Registra un nuevo cliente en el sistema realizando validaciones de formato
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

        // Creamos la entidad utilizando su constructor seguro
        var client = new Client(email, password);

        // Agregamos el cliente al repositorio y persistimos los cambios
        _userRepository.Add(client);
        // Autenticamos automáticamente al usuario recién registrado devolviéndole su token
        return _jwtTokenGenerator.GenerateToken(client);
    }
    
    // Envía la contraseña por correo si el email existe y el usuario está activo
    public async Task ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = _userRepository.GetByEmail(email);

        if (user != null && user.Active)
        {
            var subject = "Recuperación de contraseña - CellphoneStore";
            var body = $"Hola,\n\nSolicitaste recuperar tu contraseña en CellphoneStore.\nTu contraseña actual es: {user.Password}\n\nSi no realizaste esta solicitud, ignorá este correo.";

            await _emailService.SendAsync(user.Email, subject, body);
        }
    }
}