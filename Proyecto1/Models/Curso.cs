using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Proyecto1.Models;

public class Curso
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [StringLength(20)]
    public string Codigo { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string Nombre { get; set; } = string.Empty;

    [Required]
    public Guid CuatrimestreId { get; set; }

    public Cuatrimestre? Cuatrimestre { get; set; }

    public ICollection<EstudianteCurso> EstudianteCursos { get; set; } = new List<EstudianteCurso>();

    public ICollection<Evaluacion> Evaluaciones { get; set; } = new List<Evaluacion>();
}
