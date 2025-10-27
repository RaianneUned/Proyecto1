using System;
using System.ComponentModel.DataAnnotations;

namespace Proyecto1.Models;

public class EstudianteCurso
{
    [Required]
    public Guid EstudianteId { get; set; }

    public Estudiante? Estudiante { get; set; }

    [Required]
    public Guid CursoId { get; set; }

    public Curso? Curso { get; set; }
}
