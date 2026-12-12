using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Statistics;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Lanzamientos de fuerza del equipo para el análisis de estadísticas.</summary>
public class StrengthThrowsServiceTests
{
    private static readonly Guid TeamId = Guid.NewGuid();
    private static readonly Guid OtherTeam = Guid.NewGuid();
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Beto = Guid.NewGuid();

    private static ApplicationDbContext Db()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Users.Add(new User { UserId = Ana, FirstName = "Ana", LastName = "Ruiz", Email = "a@x.com", CreatedAt = DateTime.UtcNow });
        db.Users.Add(new User { UserId = Beto, FirstName = "Beto", Email = "b@x.com", CreatedAt = DateTime.UtcNow });

        void Eval(Guid team, string state, DateTime date, string? source, params (Guid Athlete, decimal[] Scores)[] athletes)
        {
            var id = Guid.NewGuid();
            db.AssessStrengths.Add(new AssessStrength
            {
                AssessStrengthId = id, TeamId = team, CoachId = Coach, EvaluationDate = date,
                CreatedAt = date, State = state, Source = source,
            });
            foreach (var (athlete, scores) in athletes)
                for (var i = 0; i < scores.Length; i++)
                    db.EvaluationDetailStrengths.Add(new EvaluationDetailStrength
                    {
                        EvaluationDetailStrengthId = Guid.NewGuid(), AssessStrengthId = id, AthleteId = athlete,
                        ThrowOrder = scores.Length - i, // desordenados a propósito
                        TargetDistance = 1.5m + i, ScoreObtained = scores[i], Deviation = source == "excel" ? 2 : null,
                        BoxNumber = 1, Status = true, CreatedAt = date,
                    });
        }

        Eval(TeamId, "T", new DateTime(2026, 9, 1), "excel", (Ana, new decimal[] { 5, 3, 0 }));
        Eval(TeamId, "T", new DateTime(2026, 8, 1), null, (Ana, new decimal[] { 4, 4 }), (Beto, new decimal[] { 1, 2 }));
        Eval(TeamId, "A", new DateTime(2026, 10, 1), null, (Ana, new decimal[] { 5 })); // en curso: no cuenta
        Eval(TeamId, "C", new DateTime(2026, 10, 2), null, (Ana, new decimal[] { 5 })); // cancelada: no cuenta
        Eval(OtherTeam, "T", new DateTime(2026, 10, 3), null, (Ana, new decimal[] { 5 })); // otro equipo
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task Devuelve_las_evaluaciones_terminadas_del_equipo_por_atleta_y_en_orden()
    {
        var r = await new StrengthThrowsService(Db(), NullLogger<StrengthThrowsService>.Instance).GetAsync(TeamId, null);

        r.Success.Should().BeTrue();
        var evs = r.Data!.Evaluations;
        evs.Should().HaveCount(3);
        evs.Select(e => e.Date).Should().BeInAscendingOrder();
        evs.Select(e => e.AthleteName).Should().Contain(new[] { "Ana Ruiz", "Beto" });

        var excel = evs.Single(e => e.Source == "excel");
        excel.Throws.Select(t => (int)t[0]!).Should().Equal(1, 2, 3);
        excel.Throws[0][3].Should().Be(2); // desviación
    }

    [Fact]
    public async Task Un_atleta_solo_ve_sus_lanzamientos()
    {
        var r = await new StrengthThrowsService(Db(), NullLogger<StrengthThrowsService>.Instance).GetAsync(TeamId, Beto);
        r.Data!.Evaluations.Should().ContainSingle().Which.AthleteId.Should().Be(Beto);
    }
}
