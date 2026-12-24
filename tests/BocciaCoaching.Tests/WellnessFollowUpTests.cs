using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Wellness;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Wellness;
using BocciaCoaching.Services;
using BocciaCoaching.Services.Wellness;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Cuestionario de bienestar: el detalle (zonas de dolor, fatiga, estrés) se guarda y se devuelve.</summary>
public class WellnessFollowUpTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    // Cuerpo tal como lo envía la app (WellnessAnswers.toJson) en un día en rojo.
    private const string RedDay = """
        {"fatigue":2,"sleep":2,"musclePain":1,"stress":3,"mood":3,"observations":"Me duele al lanzar","teamId":null,
         "followUp":{"painAreas":[{"id":"deltoides_f","name":"Deltoides anterior","side":"right","muscleIds":["deltoides_der_f"]}],
                     "painIntensity":7,"painNote":"Más fuerte al lanzar","painNature":["sharp"],"painBehavior":"duringMovement"}}
        """;

    [Fact]
    public async Task En_rojo_guarda_y_devuelve_el_detalle_que_envia_la_app()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var athlete = Guid.NewGuid();
        db.Users.Add(new User { UserId = athlete, FirstName = "Nicol", LastName = "X", Email = "nicol@x.com", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = new WellnessService(new WellnessRepository(db), TimeProvider.System);
        var me = new WellnessRequester(athlete, false, false, true, TimeZoneInfo.Utc);

        var dto = JsonSerializer.Deserialize<SubmitMyWellnessDto>(RedDay, Web)!;
        var created = await service.SubmitMyWellnessAsync(me, dto);

        created.Success.Should().BeTrue(created.Message);
        created.Data!.ReadinessLevel.Should().Be("Red");
        db.DailyWellnessAssessments.Single().FollowUpJson.Should().Contain("deltoides_der_f");

        // La respuesta (y el historial) traen followUp como objeto, no el texto guardado.
        var read = await service.GetTodayWellnessAsync(me, athlete);
        var json = JsonSerializer.Serialize(read.Data, Web);
        json.Should().Contain("\"followUp\":{").And.NotContain("followUpJson");
        read.Data!.FollowUp!.Value.GetProperty("painIntensity").GetInt32().Should().Be(7);
        (await service.GetAthleteHistoryAsync(me, athlete)).Data!.Records.Single().FollowUp.Should().NotBeNull();

        // Al corregir el cuestionario con el detalle, se conserva el nuevo.
        var update = JsonSerializer.Deserialize<UpdateDailyWellnessDto>(RedDay.Replace("\"painIntensity\":7", "\"painIntensity\":5"), Web)!;
        update.DailyWellnessId = created.Data.DailyWellnessId;
        (await service.UpdateDailyWellnessAsync(me, update)).Data!.FollowUp!.Value.GetProperty("painIntensity").GetInt32().Should().Be(5);
    }
}
