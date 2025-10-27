using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Proyecto1.Data;
using Proyecto1.Models;
using Proyecto1.Models.ViewModels;

namespace Proyecto1.Controllers;

[Authorize]
public class EvaluacionesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<EvaluacionesController> _logger;

    private static readonly string[] TipoParticipacionOptions = new[]
    {
        "Participación en clase",
        "Proyecto",
        "Investigación",
        "Examen",
        "Tutoría"
    };

    private static readonly string[] EstadoOptions = new[]
    {
        "Aprobado",
        "Reprobado",
        "Pendiente"
    };

    public EvaluacionesController(ApplicationDbContext context, ILogger<EvaluacionesController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Index()
    {
        var model = new EvaluacionPageViewModel
        {
            TipoParticipacionOptions = TipoParticipacionOptions,
            EstadoOptions = EstadoOptions
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> BuscarEstudiantes(string term)
    {
        term = (term ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(term))
        {
            return Json(Array.Empty<EstudianteBusquedaItem>());
        }

        var pattern = $"%{term}%";

        var results = await _context.Estudiantes
            .AsNoTracking()
            .Where(e =>
                EF.Functions.Like(e.Nombre, pattern) ||
                EF.Functions.Like(e.Apellidos, pattern) ||
                EF.Functions.Like(e.Identificacion, pattern))
            .OrderBy(e => e.Apellidos)
            .ThenBy(e => e.Nombre)
            .Take(15)
            .Select(e => new EstudianteBusquedaItem(
                e.Id,
                $"{e.Nombre} {e.Apellidos}",
                e.Identificacion,
                e.Email))
            .ToListAsync();

        return Json(results);
    }

    [HttpGet]
    public async Task<IActionResult> DetallesEstudiante(Guid id)
    {
        var estudiante = await _context.Estudiantes
            .AsNoTracking()
            .Include(e => e.Cuatrimestre)
            .Include(e => e.EstudianteCursos)
                .ThenInclude(ec => ec.Curso)
            .SingleOrDefaultAsync(e => e.Id == id);

        if (estudiante is null)
        {
            return NotFound();
        }

        var evaluaciones = await _context.Evaluaciones
            .AsNoTracking()
            .Where(ev => ev.EstudianteId == estudiante.Id && ev.CuatrimestreId == estudiante.CuatrimestreId)
            .ToListAsync();

        var cursos = estudiante.EstudianteCursos
            .OrderBy(ec => ec.Curso!.Nombre)
            .Select(ec =>
            {
                var evaluacion = evaluaciones.FirstOrDefault(ev => ev.CursoId == ec.CursoId);
                return new CursoEvaluacionDto(
                    ec.CursoId,
                    ec.Curso!.Codigo,
                    ec.Curso.Nombre,
                    evaluacion is null
                        ? null
                        : new EvaluacionResumenDto(
                            evaluacion.Id,
                            evaluacion.CursoId,
                            evaluacion.Nota,
                            evaluacion.TipoParticipacion,
                            evaluacion.Estado,
                            evaluacion.Observaciones,
                            evaluacion.RegistradaEnUtc));
            })
            .ToList();

        var ultimaEvaluacion = evaluaciones
            .OrderByDescending(ev => ev.RegistradaEnUtc)
            .FirstOrDefault();

        var dto = new EstudianteDetalleDto(
            estudiante.Id,
            estudiante.CuatrimestreId,
            $"{estudiante.Nombre} {estudiante.Apellidos}",
            estudiante.Identificacion,
            estudiante.Email,
            $"{estudiante.Cuatrimestre?.Nombre} {estudiante.Cuatrimestre?.Anio}",
            cursos,
            ultimaEvaluacion is null
                ? null
                : new EvaluacionResumenDto(
                    ultimaEvaluacion.Id,
                    ultimaEvaluacion.CursoId,
                    ultimaEvaluacion.Nota,
                    ultimaEvaluacion.TipoParticipacion,
                    ultimaEvaluacion.Estado,
                    ultimaEvaluacion.Observaciones,
                    ultimaEvaluacion.RegistradaEnUtc));

        return Json(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Registrar([FromBody] EvaluacionRegistroRequest request)
    {
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage
                             ?? "Los datos enviados no son válidos.";
            return Json(new { success = false, message = firstError });
        }

        var docenteIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(docenteIdClaim) || !Guid.TryParse(docenteIdClaim, out var docenteId))
        {
            return Json(new { success = false, message = "No fue posible identificar al docente autenticado." });
        }

        var estudiante = await _context.Estudiantes
            .Include(e => e.EstudianteCursos)
            .SingleOrDefaultAsync(e => e.Id == request.EstudianteId);

        if (estudiante is null)
        {
            return Json(new { success = false, message = "El estudiante seleccionado no existe." });
        }

        if (estudiante.CuatrimestreId != request.CuatrimestreId)
        {
            return Json(new { success = false, message = "El cuatrimestre no coincide con el del estudiante." });
        }

        var cursoAsignado = estudiante.EstudianteCursos.Any(ec => ec.CursoId == request.CursoId);
        if (!cursoAsignado)
        {
            return Json(new { success = false, message = "El estudiante no está inscrito en el curso seleccionado." });
        }

        var curso = await _context.Cursos
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.CursoId);

        if (curso is null)
        {
            return Json(new { success = false, message = "El curso seleccionado no existe." });
        }

        if (curso.CuatrimestreId != request.CuatrimestreId)
        {
            return Json(new { success = false, message = "El curso no pertenece al cuatrimestre indicado." });
        }

        var evaluacion = await _context.Evaluaciones
            .SingleOrDefaultAsync(ev =>
                ev.EstudianteId == request.EstudianteId &&
                ev.CursoId == request.CursoId &&
                ev.CuatrimestreId == request.CuatrimestreId);

        var fechaRegistro = DateTimeOffset.UtcNow;
        var mensaje = evaluacion is null
            ? "Evaluación registrada correctamente."
            : "Evaluación actualizada correctamente.";

        if (evaluacion is null)
        {
            evaluacion = new Evaluacion
            {
                EstudianteId = request.EstudianteId,
                CursoId = request.CursoId,
                CuatrimestreId = request.CuatrimestreId,
                DocenteId = docenteId,
                Nota = Math.Round(request.Nota, 2, MidpointRounding.AwayFromZero),
                Observaciones = string.IsNullOrWhiteSpace(request.Observaciones) ? null : request.Observaciones.Trim(),
                TipoParticipacion = request.TipoParticipacion.Trim(),
                Estado = request.Estado.Trim(),
                RegistradaEnUtc = fechaRegistro
            };

            _context.Evaluaciones.Add(evaluacion);
        }
        else
        {
            evaluacion.Nota = Math.Round(request.Nota, 2, MidpointRounding.AwayFromZero);
            evaluacion.Observaciones = string.IsNullOrWhiteSpace(request.Observaciones) ? null : request.Observaciones.Trim();
            evaluacion.TipoParticipacion = request.TipoParticipacion.Trim();
            evaluacion.Estado = request.Estado.Trim();
            evaluacion.DocenteId = docenteId;
            evaluacion.RegistradaEnUtc = fechaRegistro;
        }

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Error al registrar la evaluación del estudiante {EstudianteId}", request.EstudianteId);
            return Json(new { success = false, message = "No fue posible guardar la evaluación. Intenta nuevamente." });
        }

        var evaluacionDto = new EvaluacionResumenDto(
            evaluacion.Id,
            evaluacion.CursoId,
            evaluacion.Nota,
            evaluacion.TipoParticipacion,
            evaluacion.Estado,
            evaluacion.Observaciones,
            evaluacion.RegistradaEnUtc);

        return Json(new
        {
            success = true,
            message = mensaje,
            evaluacion = evaluacionDto,
            curso = new { curso.Id, curso.Nombre, curso.Codigo }
        });
    }
}
