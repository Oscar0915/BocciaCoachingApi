using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Planning;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Bloques propios del banco de ejercicios y mover ejercicios entre bloques.</summary>
public class BankBlocksTests
{
    private static readonly Guid Me = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    private static (ExerciseBankService, ApplicationDbContext) Create()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        foreach (var (id, name) in new[] { (Me, "Oscar"), (Other, "Laura") })
            db.Users.Add(new User { UserId = id, FirstName = name, LastName = "X", Email = $"{name}@x.com", CreatedAt = DateTime.UtcNow });
        db.SaveChanges();
        var catalog = new Mock<ITechnicalCatalogService>();
        catalog.Setup(c => c.GetNamesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(TechnicalNames.Empty);
        return (new ExerciseBankService(db, catalog.Object, NullLogger<ExerciseBankService>.Instance), db);
    }

    private static SaveBankExerciseDto Exercise(string key) => new() { ComponentKey = key, Name = "Escalera de distancias" };

    [Theory]
    [InlineData("  Fuerza   explosiva ", "Fuerza explosiva", null)]
    [InlineData("A", null, "Escribe el nombre del bloque.")]
    public void NombreDelBloque(string input, string? name, string? error)
        => ExerciseBankService.CleanBlockName(input).Should().Be((name, error));

    [Fact]
    public async Task CrearBloque_UsarloYMoverEjercicios()
    {
        var (svc, _) = Create();
        var block = (await svc.CreateBlockAsync(Me, new SaveBankBlockDto { Name = "Fuerza explosiva" })).Data;
        block.Key.Should().StartWith("blk-");

        (await svc.CreateBlockAsync(Me, new SaveBankBlockDto { Name = "fuerza EXPLOSIVA" })).Status.Should().Be(ResultStatus.Invalid);
        (await svc.CreateBlockAsync(Me, new SaveBankBlockDto { Name = "Propulsión" })).Status.Should().Be(ResultStatus.Invalid);

        var created = await svc.CreateAsync(Me, Exercise(block.Key));
        created.Status.Should().Be(ResultStatus.Ok);
        created.Data.ComponentName.Should().Be("Fuerza explosiva");

        // Otro entrenador no puede usar mi bloque.
        (await svc.CreateAsync(Other, Exercise(block.Key))).Status.Should().Be(ResultStatus.Invalid);

        var blocks = (await svc.BlocksAsync(Me)).Data;
        blocks.Should().HaveCount(5);
        blocks.Last().Exercises.Should().Be(1);
        (await svc.BlocksAsync(Other)).Data.Should().HaveCount(4);

        var id = Guid.Parse(created.Data.Id);
        (await svc.MoveAsync(Other, false, id, new MoveBankExerciseDto { ComponentKey = "saremas" })).Status.Should().Be(ResultStatus.Forbidden);
        (await svc.DeleteBlockAsync(Me, block.Id!.Value)).Status.Should().Be(ResultStatus.Invalid);

        var moved = await svc.MoveAsync(Me, false, id, new MoveBankExerciseDto { ComponentKey = "saremas" });
        moved.Data.ComponentKey.Should().Be("saremas");
        (await svc.MoveAsync(Me, false, id, new MoveBankExerciseDto { ComponentKey = "blk-nada" })).Status.Should().Be(ResultStatus.Invalid);

        (await svc.DeleteBlockAsync(Me, block.Id!.Value)).Status.Should().Be(ResultStatus.Ok);
    }

    [Fact]
    public async Task EjercicioPublicoEnBloqueDeOtro_MuestraElNombreDelBloque()
    {
        var (svc, _) = Create();
        var block = (await svc.CreateBlockAsync(Other, new SaveBankBlockDto { Name = "Lectura de juego" })).Data;
        var dto = Exercise(block.Key);
        dto.Visibility = "publico";
        (await svc.CreateAsync(Other, dto)).Status.Should().Be(ResultStatus.Ok);

        var list = (await svc.ListAsync(Me)).Data;
        list.Single(e => !e.IsBase).ComponentName.Should().Be("Lectura de juego");
    }

    [Fact]
    public async Task RenombrarYLimiteDeBloques()
    {
        var (svc, _) = Create();
        var block = (await svc.CreateBlockAsync(Me, new SaveBankBlockDto { Name = "Uno" })).Data;
        (await svc.RenameBlockAsync(Me, block.Id!.Value, new SaveBankBlockDto { Name = "Táctica" })).Data.Name.Should().Be("Táctica");
        (await svc.RenameBlockAsync(Other, block.Id!.Value, new SaveBankBlockDto { Name = "X1" })).Status.Should().Be(ResultStatus.NotFound);
        for (var i = 1; i < ExerciseBankService.MaxBlocks; i++)
            await svc.CreateBlockAsync(Me, new SaveBankBlockDto { Name = $"Bloque {i}" });
        (await svc.CreateBlockAsync(Me, new SaveBankBlockDto { Name = "Uno más" })).Status.Should().Be(ResultStatus.Invalid);
    }
}
