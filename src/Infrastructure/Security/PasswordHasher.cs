using System.Security.Cryptography;
using Application.Interfaces;

namespace Infrastructure.Security;

// Implementa el hasheo y la verificación segura de contraseñas mediante PBKDF2 con salt aleatorio
public class PasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16;          // 16 bytes de salt aleatorio por contraseña
    private const int KeySize = 32;           // 32 bytes para la clave derivada/hash
    private const int Iterations = 100_000;   // Cantidad de iteraciones para encarecer ataques de fuerza bruta

    // Genera un hash seguro combinando un salt nuevo y la contraseña con PBKDF2-SHA256
    public string Hash(string password)
    {
        // Generamos un salt aleatorio único para que dos contraseñas iguales produzcan hashes distintos
        var salt = RandomNumberGenerator.GetBytes(SaltSize);

        // Derivamos el hash aplicando PBKDF2 con HMAC-SHA256 y el número de iteraciones configurado
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            KeySize);

        // Guardamos ambos valores en Base64 separados por ':' para poder extraer el salt al verificar
        return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }

    // Verifica si una contraseña en texto plano coincide con un hash almacenado previamente
    public bool Verify(string password, string passwordHash)
    {
        // Separamos el salt y el hash guardado; si no tiene el formato esperado, es inválido
        var parts = passwordHash.Split(':');
        if (parts.Length != 2)
            return false;

        // Reconstruimos el salt original y el hash esperado desde Base64
        var salt = Convert.FromBase64String(parts[0]);
        var expectedHash = Convert.FromBase64String(parts[1]);

        // Recalculamos el hash usando el mismo salt y los mismos parámetros de PBKDF2
        var actualHash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            KeySize);

        // Comparamos en tiempo constante para evitar ataques de temporización 
        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }
}