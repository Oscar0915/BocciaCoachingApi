using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Planning;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Banco de ejercicios: base del Modelo COA y validación de los propios.</summary>
public class ExerciseBankTests
{
    private static readonly Guid Team = Guid.NewGuid();

    private static SaveBankExerciseDto Valid() => new()
    {
        ComponentKey = "Propulsion",
        Name = "Escalera de distancias",
        Objective = "Transferir el control de fuerza entre boxes",
        Method = "Propio",
        Modalities = new() { "individual" },
        Categories = new() { "bc3" },
        Level = "intermedio",
        DefaultThrows = 40,
        ThrowsPerSet = 10,
        GoalMode = "volumen",
        MinHitsPerSet = 6,
        Modality = "individual",
        Box = 3,
        JackX = 420,
        JackY = 650,
        Visibility = "equipo",
    };

    [Fact]
    public void Base_has_the_coa_exercises_of_the_four_components()
    {
        var list = ExerciseBankService.BaseExercises(TechnicalNames.Empty);
        list.Select(e => e.ComponentKey).Distinct().Should().BeEquivalentTo(MicroTemplateCatalog.ComponentKeys);
        list.Should().OnlyContain(e => e.IsBase && e.Method == "coa" && e.Id.StartsWith("coa:"));
        list.Should().Contain(e => e.Code == "CAD" && e.Name == "Cadencia");
    }

    [Fact]
    public void Valid_exercise_is_normalized()
    {
        var e = new BankExercise();
        ExerciseBankService.Apply(e, Valid(), new[] { Team }).Should().BeNull();
        e.ComponentKey.Should().Be("propulsion");
        e.Code.Should().Be("EDD");
        e.Method.Should().Be("propio");
        e.Categories.Should().Be("BC3");
        e.TeamId.Should().Be(Team); // único equipo: se usa ese
        e.Meters.Should().Be(6.7);  // diagonal desde el cajón 3
    }

    [Fact]
    public void Invalid_values_are_rejected()
    {
        var dto = Valid();
        dto.ComponentKey = "fisico";
        ExerciseBankService.Apply(new BankExercise(), dto, new[] { Team }).Should().Contain("componente");

        dto = Valid();
        dto.GoalMode = "aciertos";
        dto.TargetHits = 50;
        ExerciseBankService.Apply(new BankExercise(), dto, new[] { Team }).Should().Contain("aciertos");

        dto = Valid();
        dto.TeamId = Guid.NewGuid();
        ExerciseBankService.Apply(new BankExercise(), dto, new[] { Team }).Should().Contain("equipo");
    }
}
