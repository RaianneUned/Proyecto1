using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Proyecto1.Data;
using Proyecto1.Models.ViewModels;

namespace Proyecto1.Controllers;

[Authorize]
public class EstadisticasController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<EstadisticasController> _logger;

    public EstadisticasController(ApplicationDbContext context, ILogger<EstadisticasController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var cuatrimestres = await _context.Cuatrimestres
            .AsNoTracking()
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

        var model = new EstadisticasPageViewModel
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

    [HttpGet]
    public async Task<IActionResult> Resumen(Guid cuatrimestreId, Guid cursoId)
    {
        if (cuatrimestreId == Guid.Empty || cursoId == Guid.Empty)
        {
            return Json(new { success = false, message = "Debes seleccionar un cuatrimestre y un curso válidos." });
        }

        var curso = await _context.Cursos
            .AsNoTracking()
            .Where(c => c.Id == cursoId && c.CuatrimestreId == cuatrimestreId)
            .Select(c => new { c.Id, c.Nombre, c.Codigo })
            .SingleOrDefaultAsync();

        if (curso is null)
        {
            return Json(new { success = false, message = "El curso seleccionado no pertenece al cuatrimestre indicado." });
        }

        var totalInscritos = await _context.EstudianteCursos
            .AsNoTracking()
            .Where(ec => ec.CursoId == cursoId && ec.Estudiante!.CuatrimestreId == cuatrimestreId)
            .CountAsync();

        var evaluacionesQuery = _context.Evaluaciones
            .AsNoTracking()
            .Where(ev => ev.CursoId == cursoId && ev.CuatrimestreId == cuatrimestreId);

        var totalParticipantes = await evaluacionesQuery
            .Select(ev => ev.EstudianteId)
            .Distinct()
            .CountAsync();

        var conteoPorEstado = await evaluacionesQuery
            .GroupBy(ev => ev.Estado)
            .Select(g => new
            {
                Estado = g.Key,
                Conteo = g.Count()
            })
            .ToListAsync();

        int ObtenerConteo(string estado)
        {
            var item = conteoPorEstado.FirstOrDefault(x => x.Estado == estado);
            return item?.Conteo ?? 0;
        }

        var totalAprobados = ObtenerConteo("Aprobado");
        var totalReprobados = ObtenerConteo("Reprobado");
        var totalPendientes = ObtenerConteo("Pendiente");

        decimal participationPct = totalInscritos == 0
            ? 0m
            : Math.Round((decimal)totalParticipantes / totalInscritos * 100m, 2, MidpointRounding.AwayFromZero);

        decimal aprobadosPct = totalInscritos == 0
            ? 0m
            : Math.Round((decimal)totalAprobados / totalInscritos * 100m, 2, MidpointRounding.AwayFromZero);

        decimal reprobadosPct = totalInscritos == 0
            ? 0m
            : Math.Round((decimal)totalReprobados / totalInscritos * 100m, 2, MidpointRounding.AwayFromZero);

        decimal pendientesPct = totalInscritos == 0
            ? 0m
            : Math.Round((decimal)totalPendientes / totalInscritos * 100m, 2, MidpointRounding.AwayFromZero);

        var resumen = new EstadisticasResumenDto(
            cuatrimestreId,
            cursoId,
            totalInscritos,
            totalParticipantes,
            participationPct,
            totalAprobados,
            totalReprobados,
            totalPendientes,
            aprobadosPct,
            reprobadosPct,
            pendientesPct);

        return Json(new
        {
            success = true,
            curso,
            resumen
        });
    }
}
