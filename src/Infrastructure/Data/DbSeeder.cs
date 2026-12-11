using Domain.Entities;
using Infrastructure.Security;
using Microsoft.Extensions.Configuration;

namespace Infrastructure.Data;

public static class DbSeeder
{
    public static void Seed(ApplicationContext context, IConfiguration configuration)
    {
        // Si ya existe algún Superadmin no creamos uno nuevo 
        if (context.Superadmins.Any())
            return;

        var superAdminSection = configuration.GetSection("SuperAdmin");
        var email = superAdminSection["Email"];
        var password = superAdminSection["Password"];

        // Si no hay credenciales no se crea nada
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return;

        // Hasheamos la contraseña inicial del Superadmin antes de persistirla
        var passwordHasher = new PasswordHasher();
        var passwordHash = passwordHasher.Hash(password);

        // Usamos el constructor seguro de la entidad (Encapsulamiento POO)
        var superadmin = new Superadmin(email.Trim().ToLowerInvariant(), passwordHash);

        context.Superadmins.Add(superadmin);
        context.SaveChanges();
    }
}