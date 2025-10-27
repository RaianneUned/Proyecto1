using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Proyecto1.Models;
using Proyecto1.Data;
using Proyecto1.Services;

namespace Proyecto1.Seed;

public static class SeedData
{
    public static async Task EnsureSeededAsync(IServiceProvider services)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var passwordHasher = services.GetRequiredService<IPasswordHasher>();
        var configuration = services.GetRequiredService<IConfiguration>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("SeedData");

        await context.Database.EnsureCreatedAsync();

        var docenteSection = configuration.GetSection("DefaultDocente");
        var userName = docenteSection.GetValue<string>("UserName");
        var email = docenteSection.GetValue<string>("Email");
        var password = docenteSection.GetValue<string>("Password");

        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("DefaultDocente configuration is missing. Skipping seed.");
            return;
        }

        var existingUser = await context.Docentes.SingleOrDefaultAsync(d => d.UserName == userName);
        if (existingUser != null)
        {
            var updated = false;

            if (!string.IsNullOrWhiteSpace(email) && !string.Equals(existingUser.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                existingUser.Email = email;
                updated = true;
            }

            if (!passwordHasher.VerifyPassword(existingUser.PasswordHash, password))
            {
                existingUser.PasswordHash = passwordHasher.HashPassword(password);
                updated = true;
            }

            if (existingUser.FailedAttempts != 0 || existingUser.LockoutEndUtc is not null)
            {
                existingUser.FailedAttempts = 0;
                existingUser.LockoutEndUtc = null;
                updated = true;
            }

            if (updated)
            {
                context.Docentes.Update(existingUser);
                await context.SaveChangesAsync();
                logger.LogInformation("Docente {UserName} actualizado durante el seed.", userName);
            }

            return;
        }

        var docente = new Docente
        {
            UserName = userName,
            Email = email,
            PasswordHash = passwordHasher.HashPassword(password),
            FailedAttempts = 0,
            LockoutEndUtc = null
        };

        await context.Docentes.AddAsync(docente);
        await context.SaveChangesAsync();

        logger.LogInformation("Docente inicial {UserName} creado.", userName);

        await SeedCuatrimestresYCursosAsync(context, logger);
    }

    private static async Task SeedCuatrimestresYCursosAsync(ApplicationDbContext context, ILogger logger)
    {
        var cuatrimestres = new[]
        {
            new
            {
                Nombre = "I Cuatrimestre",
                Anio = DateTime.UtcNow.Year,
                Cursos = new[]
                {
                    new { Codigo = "MAT101", Nombre = "Matemática Básica" },
                    new { Codigo = "LEN102", Nombre = "Lengua y Comunicación" },
                    new { Codigo = "HIS105", Nombre = "Historia General" }
                }
            },
            new
            {
                Nombre = "II Cuatrimestre",
                Anio = DateTime.UtcNow.Year,
                Cursos = new[]
                {
                    new { Codigo = "PRO201", Nombre = "Programación I" },
                    new { Codigo = "FIS205", Nombre = "Física Aplicada" },
                    new { Codigo = "ING210", Nombre = "Inglés Técnico" }
                }
            }
        };

        foreach (var item in cuatrimestres)
        {
            var existingCuatrimestre = await context.Cuatrimestres
                .Include(c => c.Cursos)
                .SingleOrDefaultAsync(c => c.Nombre == item.Nombre && c.Anio == item.Anio);

            if (existingCuatrimestre is null)
            {
                var cuatrimestre = new Cuatrimestre
                {
                    Nombre = item.Nombre,
                    Anio = item.Anio,
                    Cursos = item.Cursos.Select(c => new Curso
                    {
                        Codigo = c.Codigo,
                        Nombre = c.Nombre
                    }).ToList()
                };

                await context.Cuatrimestres.AddAsync(cuatrimestre);
                logger.LogInformation("Cuatrimestre {Nombre} {Anio} creado con {Cursos} cursos.", item.Nombre, item.Anio, cuatrimestre.Cursos.Count);
            }
            else
            {
                foreach (var course in item.Cursos)
                {
                    if (!existingCuatrimestre.Cursos.Any(c => c.Codigo == course.Codigo))
                    {
                        existingCuatrimestre.Cursos.Add(new Curso
                        {
                            Codigo = course.Codigo,
                            Nombre = course.Nombre,
                            CuatrimestreId = existingCuatrimestre.Id
                        });
                        logger.LogInformation("Curso {Codigo} agregado al cuatrimestre {Nombre}.", course.Codigo, existingCuatrimestre.Nombre);
                    }
                }
            }
        }

        await context.SaveChangesAsync();
    }
}
