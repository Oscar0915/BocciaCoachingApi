using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.AssessSaremas;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.AssessSaremas;
using BocciaCoaching.Repositories.Interfaces.ITeams;
using BocciaCoaching.Services;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.SaremasDesign;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests
{
    /// <summary>ES: SAREMAS+ con ambas manos eligiendo la mano en cada lanzamiento.</summary>
    public class SaremasHandPerThrowTests
    {
        private static ApplicationDbContext Db() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options);

        private static AssessSaremasService Service(ApplicationDbContext db)
        {
            var teams = new Mock<ITeamValidationRepository>();
            teams.Setup(t => t.ValidateTeam(It.IsAny<Team>())).ReturnsAsync(true);
            return new AssessSaremasService(new AssessSaremasRepository(db), new ValidationsAssessSaremasRepository(db),
                teams.Object, new Mock<INotificationService>().Object, new SaremasTemplateService(db));
        }

        private static RequestAddSaremasDetailDto Throw(Guid eval, Guid athlete, int n, string? hand) => new()
        {
            SaremasEvalId = eval, AthleteId = athlete, ThrowNumber = n, Hand = hand,
            Diagonal = "Roja", TechnicalComponent = "Romper", ScoreObtained = 4,
        };

        private static async Task<Guid> StartAsync(AssessSaremasService s, string mode)
        {
            var r = await s.CreateEvaluation(new AddSaremasEvaluationDto
            {
                Description = "Prueba", TeamId = Guid.NewGuid(), CoachId = Guid.NewGuid(), HandMode = mode,
            });
            r.Success.Should().BeTrue(r.Message);
            return r.Data!.SaremasEvaluationId;
        }

        [Fact]
        public async Task Con28LanzamientosSeCompletaYCalculaElPuntaje()
        {
            await using var db = Db();
            var s = Service(db);
            var eval = await StartAsync(s, "elegir");
            var athlete = Guid.NewGuid();

            for (var n = 1; n <= 28; n++)
            {
                var r = await s.AddThrowDetail(Throw(eval, athlete, n, n % 3 == 0 ? "izquierda" : "derecha"));
                r.Success.Should().BeTrue(r.Message);
            }

            var e = await db.SaremasEvaluations.AsNoTracking().SingleAsync();
            e.State.Should().Be("Completed");
            e.TotalScore.Should().Be(112);
            (await s.GetEvaluationStatistics(eval)).Data!.MaxPossibleScore.Should().Be(140);
        }

        [Fact]
        public async Task CorregirLaManoActualizaElMismoLanzamiento()
        {
            await using var db = Db();
            var s = Service(db);
            var eval = await StartAsync(s, "elegir");
            var athlete = Guid.NewGuid();

            await s.AddThrowDetail(Throw(eval, athlete, 1, "derecha"));
            (await s.AddThrowDetail(Throw(eval, athlete, 1, "izquierda"))).Success.Should().BeTrue();

            (await db.SaremasThrows.AsNoTracking().SingleAsync()).Hand.Should().Be("izquierda");
        }

        [Fact]
        public async Task GuardaYDevuelveLaPosicionDeLaCancha()
        {
            await using var db = Db();
            var s = Service(db);
            var eval = await StartAsync(s, "elegir");
            var athlete = Guid.NewGuid();
            var dto = Throw(eval, athlete, 1, "derecha");
            dto.PositionX = 3.9;
            dto.PositionY = 7.5;
            (await s.AddThrowDetail(dto)).Success.Should().BeTrue();

            var saved = (await s.GetEvaluationDetails(eval)).Data!.Throws.Single();
            saved.PositionX.Should().Be(3.9);
            saved.PositionY.Should().Be(7.5);
        }

        [Fact]
        public async Task GuardaElPuntajeExactoYElEnteroParaLasAppsInstaladas()
        {
            await using var db = Db();
            var s = Service(db);
            var eval = await StartAsync(s, "elegir");
            var athlete = Guid.NewGuid();
            foreach (var (n, value) in new[] { (1, 3.75), (2, 2.05) })
            {
                var dto = Throw(eval, athlete, n, "derecha");
                dto.ScoreValue = value;
                (await s.AddThrowDetail(dto)).Success.Should().BeTrue();
            }

            var throws = await db.SaremasThrows.AsNoTracking().OrderBy(t => t.ThrowNumber).ToListAsync();
            throws.Select(t => t.ScoreValue).Should().Equal(3.75, 2.05);
            throws.Select(t => t.ScoreObtained).Should().Equal(4, 2);
            (await s.GetEvaluationStatistics(eval)).Data!.AverageScore.Should().Be(2.9);
        }

        [Fact]
        public async Task ElPuntajeExactoFueraDeRangoSeRechaza()
        {
            await using var db = Db();
            var s = Service(db);
            var eval = await StartAsync(s, "elegir");
            foreach (var value in new[] { -0.1, 5.1, double.NaN })
            {
                var dto = Throw(eval, Guid.NewGuid(), 1, "derecha");
                dto.ScoreValue = value;
                (await s.AddThrowDetail(dto)).Success.Should().BeFalse();
            }
        }

        [Fact]
        public async Task SinManoSeRechaza()
        {
            await using var db = Db();
            var s = Service(db);
            var eval = await StartAsync(s, "elegir");
            (await s.AddThrowDetail(Throw(eval, Guid.NewGuid(), 1, null))).Success.Should().BeFalse();
        }

        [Fact]
        public async Task LaSimultaneaAnteriorConservaDosLanzamientosPorZona()
        {
            await using var db = Db();
            var s = Service(db);
            var eval = await StartAsync(s, "ambas");
            var athlete = Guid.NewGuid();
            await s.AddThrowDetail(Throw(eval, athlete, 1, "derecha"));
            await s.AddThrowDetail(Throw(eval, athlete, 1, "izquierda"));
            (await db.SaremasThrows.CountAsync()).Should().Be(2);
        }

        [Fact]
        public void FuerzaYDireccionNoPermitenElegirLaMano()
        {
            EvaluationHands.ValidateSetup("elegir", null).Error.Should().NotBeNull();
            EvaluationHands.ValidateSetup("elegir", null, allowPerThrow: true).Error.Should().BeNull();
        }

        [Theory]
        [InlineData("true", true)]
        [InlineData("false", false)]
        [InlineData("\"Activo\"", true)]
        [InlineData("\"Active\"", true)]
        [InlineData("\"Ativo\"", true)]
        public void AceptaElEstadoQueEnvianLasAppsInstaladas(string json, bool expected)
        {
            var dto = JsonSerializer.Deserialize<RequestAddSaremasDetailDto>(
                "{\"status\":" + json + "}", new JsonSerializerOptions(JsonSerializerDefaults.Web));
            dto!.Status.Should().Be(expected);
        }

        [Fact]
        public void UnEstadoDesconocidoSeRechaza()
        {
            var act = () => JsonSerializer.Deserialize<RequestAddSaremasDetailDto>(
                "{\"status\":\"otro\"}", new JsonSerializerOptions(JsonSerializerDefaults.Web));
            act.Should().Throw<JsonException>();
        }
    }
}
