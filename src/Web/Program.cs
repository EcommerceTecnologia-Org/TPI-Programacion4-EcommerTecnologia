using Microsoft.OpenApi.Models;
using System.Text;
using Application.Interfaces;
using Application.Models;
using Application.Security;
using Application.Services;
using Infrastructure.Email;
using Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Domain.Interfaces;
using Infrastructure.Data;
using Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Web.Middlewares; // Namespace del middleware global de excepciones

var builder = WebApplication.CreateBuilder(args);

// Add services to the container

builder.Services.AddControllers();


// Cadena de conexion a SQLite
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
                        ?? "Data Source=products.db";

// Registro del DbContext (Infrastructure)
builder.Services.AddDbContext<ApplicationContext>(options =>
    options.UseSqlite(connectionString));

// Registro del Repositorio (Inyeccion de dependencias)
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderDetailRepository, OrderDetailRepository>();
builder.Services.AddScoped<IPasswordHasher, PasswordHasher>();

// Repositorio genérico 
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

// Registro de Servicios (Application)
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddHttpClient<DolarService>();

// Configuración y servicio de envío de correos (SMTP)
builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("SmtpSettings"));
builder.Services.AddScoped<IEmailService, EmailService>();


// Registro del middleware para el manejo de excepciones
builder.Services.AddTransient<GlobalExceptionHandlingMiddleware>();

// Configuracion JWT
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));

var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>();
if (jwtSettings == null || Encoding.UTF8.GetByteCount(jwtSettings.Key ?? string.Empty) < 32)
{
    throw new InvalidOperationException(
        "Falta configurar Jwt:Key (mínimo 32 caracteres). Desde src/Web: dotnet user-secrets set \"Jwt:Key\" \"<clave>\"");
}

// Servicios de autenticacion 
builder.Services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
builder.Services.AddSingleton(builder.Configuration.GetSection("Frontend").Get<FrontendSettings>() ?? new FrontendSettings());
builder.Services.AddScoped<AuthService>();

// Servicios de usuarios (Cambio de rol)
builder.Services.AddScoped<UserService>();

// Configuracion de autenticacion con JWT
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
            ClockSkew = TimeSpan.Zero
        };

    });

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "TPI Programación 4 - E-commerce API",
        Version = "v1",
        Description = "API para el TP de Programación 4"
    });

    // Configuración para JWT en Swagger (Revisar prefijo Bearer en Authorize de shagger)
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Ingresá el token JWT."
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});


 builder.Services.AddAuthorization();

const string FrontendCorsPolicy = "AllowFrontend";

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCorsPolicy, policy =>
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod());
});



var app = builder.Build();

// Aplica las migraciones pendientes al arrancar (necesario en Azure, donde no hay CLI de EF)
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationContext>();
    dbContext.Database.Migrate();   // crea products.db con el schema completo si no existe

    var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    DbSeeder.Seed(dbContext, configuration);
}



// Intercepta cualquier error globalmente antes de procesar las peticiones
app.UseMiddleware<GlobalExceptionHandlingMiddleware>();

// Configure the HTTP request pipeline.
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "TPI Programación 4 - E-commerce API V1");
    c.RoutePrefix = "swagger";
});



app.UseCors(FrontendCorsPolicy);

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();