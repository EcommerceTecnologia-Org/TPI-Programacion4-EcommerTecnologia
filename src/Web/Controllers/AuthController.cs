using Application.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Web.Controllers;

[ApiController]
[Route("[controller]")]
[Tags("1. Auth")] // forzar un orden específico en la interfaz de usuario de Swagger
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService)
    {
        _authService = authService;
    }

    // Endpoint POST para iniciar sesión (público)
    [HttpPost("login")]
    [AllowAnonymous]
    public IActionResult Login([FromBody] LoginRequest request)
    {
        var result = _authService.Login(request);
        return Ok(result);
    }

    // Endpoint POST para registrar un nuevo cliente (público)
    [HttpPost("register")]
    [AllowAnonymous]
    public IActionResult Register([FromBody] RegisterRequest request)
    {
        var result = _authService.Register(request);
        return Ok(result);
    }

    // Endpoint POST para recuperar contraseña por correo (público)
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        await _authService.ForgotPasswordAsync(request);
        return Ok(new { message = "Si el correo está registrado, te enviamos un mensaje con la información." });
    }

    // Endpoint POST para restablecer la contraseña con el enlace recibido por correo (público)
    [HttpPost("reset-password")]
    [AllowAnonymous]
    public IActionResult ResetPassword([FromBody] ResetPasswordRequest request)
    {
        _authService.ResetPassword(request);
        return Ok(new { message = "Tu contraseña se actualizó correctamente." });
    }
}
