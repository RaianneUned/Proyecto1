using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Proyecto1.Data;
using Proyecto1.Models;
using Proyecto1.Models.ViewModels;
using Microsoft.Extensions.Logging;

namespace Proyecto1.Controllers;

[Authorize]
public class EstudiantesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<EstudiantesController> _logger;

    public EstudiantesController(ApplicationDbContext context, ILogger<EstudiantesController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Crear()
    {
        var cuatrimestres = await _context.Cuatrimestres
            .AsNoTracking()
            .Include(c => c.Cursos)
            .OrderByDescending(c => c.Anio)
            .ThenBy(c => c.Nombre)
            .Select(c => new CuatrimestreOption
            {
                Id = c.Id,
                Nombre = c.Nombre,
                Anio = c.Anio,
                Cursos = c.Cursos
                    .OrderBy(course => course.Nombre)
                    .Select(course => new CursoOption
                    {
                        Id = course.Id,
                        Codigo = course.Codigo,
                        Nombre = course.Nombre
                    })
                    .ToList()
            })
            .ToListAsync();

        var model = new EstudianteFormViewModel
        {
            Cuatrimestres = cuatrimestres
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Cursos(Guid cuatrimestreId)
    {
        var cursos = await _context.Cursos
            .AsNoTracking()
            .Where(c => c.CuatrimestreId == cuatrimestreId)
            .OrderBy(c => c.Nombre)
            .Select(c => new
            {
                c.Id,
                c.Codigo,
                c.Nombre
            })
            .ToListAsync();

        return Json(cursos);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear([FromBody] EstudianteCreateRequest request)
    {
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage
                ?? "Los datos enviados no son válidos.";
            return Json(new { success = false, message = firstError });
        }

        var cuatrimestreId = request.CuatrimestreId!.Value;

        var cuatrimestre = await _context.Cuatrimestres
            .Include(c => c.Cursos)
            .SingleOrDefaultAsync(c => c.Id == cuatrimestreId);

        if (cuatrimestre is null)
        {
            return Json(new { success = false, message = "El cuatrimestre seleccionado no existe." });
        }

        var selectedCourses = request.CursoIds.Distinct().ToList();
        var validCourseIds = cuatrimestre.Cursos.Select(c => c.Id).ToHashSet();
        if (!selectedCourses.All(id => validCourseIds.Contains(id)))
        {
            return Json(new { success = false, message = "Uno o más cursos seleccionados no pertenecen al cuatrimestre." });
        }

        if (await _context.Estudiantes.AnyAsync(e => e.Identificacion == request.Identificacion))
        {
            return Json(new { success = false, message = "Ya existe un estudiante con esa identificación." });
        }

        if (await _context.Estudiantes.AnyAsync(e => e.Email == request.Email))
        {
            return Json(new { success = false, message = "Ya existe un estudiante con ese correo electrónico." });
        }

        var estudiante = new Estudiante
        {
            Nombre = request.Nombre.Trim(),
            Apellidos = request.Apellidos.Trim(),
            Identificacion = request.Identificacion.Trim(),
            FechaNacimiento = request.FechaNacimiento!.Value,
            Provincia = request.Provincia.Trim(),
            Canton = request.Canton.Trim(),
            Distrito = request.Distrito.Trim(),
            Email = request.Email.Trim(),
            CuatrimestreId = cuatrimestreId
        };

        foreach (var courseId in selectedCourses)
        {
            estudiante.EstudianteCursos.Add(new EstudianteCurso
            {
                CursoId = courseId
            });
        }

        _context.Estudiantes.Add(estudiante);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Error al guardar el estudiante {Identificacion}", estudiante.Identificacion);
            return Json(new { success = false, message = "No fue posible registrar al estudiante. Intenta nuevamente." });
        }

        return Json(new { success = true, message = "Estudiante registrado correctamente." });
    }
}
