using Microsoft.EntityFrameworkCore;
using Proyecto1.Models;

namespace Proyecto1.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<Docente> Docentes => Set<Docente>();
    public DbSet<Cuatrimestre> Cuatrimestres => Set<Cuatrimestre>();
    public DbSet<Curso> Cursos => Set<Curso>();
    public DbSet<Estudiante> Estudiantes => Set<Estudiante>();
    public DbSet<EstudianteCurso> EstudianteCursos => Set<EstudianteCurso>();
    public DbSet<Evaluacion> Evaluaciones => Set<Evaluacion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Docente>(entity =>
        {
            entity.HasKey(d => d.Id);
            entity.HasIndex(d => d.UserName).IsUnique();
            entity.Property(d => d.UserName).IsRequired().HasMaxLength(256);
            entity.Property(d => d.PasswordHash).IsRequired().HasMaxLength(512);
            entity.Property(d => d.Email).HasMaxLength(256);
            entity.Property(d => d.LockoutEndUtc);
        });

        modelBuilder.Entity<Cuatrimestre>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => new { c.Anio, c.Nombre }).IsUnique();
            entity.Property(c => c.Nombre).IsRequired().HasMaxLength(100);
        });

        modelBuilder.Entity<Curso>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => new { c.CuatrimestreId, c.Codigo }).IsUnique();
            entity.Property(c => c.Codigo).IsRequired().HasMaxLength(20);
            entity.Property(c => c.Nombre).IsRequired().HasMaxLength(200);

            entity.HasOne(c => c.Cuatrimestre)
                .WithMany(q => q.Cursos)
                .HasForeignKey(c => c.CuatrimestreId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Estudiante>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Identificacion).IsUnique();
            entity.HasIndex(e => e.Email).IsUnique();
            entity.Property(e => e.Nombre).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Apellidos).IsRequired().HasMaxLength(80);
            entity.Property(e => e.Identificacion).IsRequired().HasMaxLength(20);
            entity.Property(e => e.Email).IsRequired().HasMaxLength(120);
            entity.Property(e => e.Provincia).IsRequired().HasMaxLength(60);
            entity.Property(e => e.Canton).IsRequired().HasMaxLength(60);
            entity.Property(e => e.Distrito).IsRequired().HasMaxLength(60);

            entity.HasOne(e => e.Cuatrimestre)
                .WithMany(c => c.Estudiantes)
                .HasForeignKey(e => e.CuatrimestreId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EstudianteCurso>(entity =>
        {
            entity.HasKey(ec => new { ec.EstudianteId, ec.CursoId });

            entity.HasOne(ec => ec.Estudiante)
                .WithMany(e => e.EstudianteCursos)
                .HasForeignKey(ec => ec.EstudianteId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ec => ec.Curso)
                .WithMany(c => c.EstudianteCursos)
                .HasForeignKey(ec => ec.CursoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Evaluacion>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.EstudianteId, e.CursoId, e.CuatrimestreId }).IsUnique();
            entity.Property(e => e.TipoParticipacion).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Estado).IsRequired().HasMaxLength(30);
            entity.Property(e => e.Observaciones).HasMaxLength(1000);
            entity.Property(e => e.Nota).HasPrecision(5, 2);

            entity.HasOne(e => e.Estudiante)
                .WithMany(s => s.Evaluaciones)
                .HasForeignKey(e => e.EstudianteId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Curso)
                .WithMany(c => c.Evaluaciones)
                .HasForeignKey(e => e.CursoId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Cuatrimestre)
                .WithMany(q => q.Evaluaciones)
                .HasForeignKey(e => e.CuatrimestreId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Docente)
                .WithMany(d => d.Evaluaciones)
                .HasForeignKey(e => e.DocenteId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
