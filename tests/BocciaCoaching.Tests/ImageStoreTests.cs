using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Profile;
using BocciaCoaching.Models.DTO.Signature;
using BocciaCoaching.Models.DTO.Team;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Teams;
using BocciaCoaching.Services;
using BocciaCoaching.Services.Profile;
using BocciaCoaching.Services.Signature;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Con S3 activo ninguna imagen queda en la base de datos: solo su ruta.</summary>
public class ImageStoreTests
{
    private static readonly byte[] Jpg = { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };
    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4, 5 };

    private sealed class FakeStorage(bool remote = true) : IFileStorageService
    {
        public readonly Dictionary<string, byte[]> Files = new();
        public int Reads;
        public bool IsRemote => remote;
        public Task<string> SaveFileAsync(IFormFile file, string subFolder) => throw new NotSupportedException();

        public Task<string> SaveImageAsync(byte[] data, string contentType, string subFolder, CancellationToken ct = default)
        {
            var path = $"/images/{subFolder}/{Guid.NewGuid():N}{ImageUpload.ExtensionOf(contentType)}";
            Files[path] = data;
            return Task.FromResult(path);
        }

        public Task<StoredFile?> OpenAsync(string relativePath, CancellationToken ct = default)
        {
            Reads++;
            return Task.FromResult(Files.TryGetValue(relativePath, out var d) ? new StoredFile(new MemoryStream(d), "image/jpeg", d.Length) : null);
        }

        public Task DeleteFileAsync(string relativePath)
        {
            Files.Remove(relativePath);
            return Task.CompletedTask;
        }
    }

    private static ImageStore Store(FakeStorage storage) =>
        new(storage, new MemoryCache(new MemoryCacheOptions()), NullLogger<ImageStore>.Instance);

    private static ApplicationDbContext Db() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task LaFotoDePerfilVaAS3YReemplazaALaAnterior()
    {
        var (db, storage, me) = (Db(), new FakeStorage(), Guid.NewGuid());
        db.Users.Add(new User { UserId = me, FirstName = "Ana", Email = "ana@x.com", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = new ProfilePhotoService(db, NullLogger<ProfilePhotoService>.Instance, Store(storage));

        await service.SaveAsync(me, new SaveProfilePhotoDto { Image = Convert.ToBase64String(Jpg) });
        var second = await service.SaveAsync(me, new SaveProfilePhotoDto { Image = Convert.ToBase64String(Png) });

        var saved = (await db.Users.AsNoTracking().SingleAsync()).Image;
        saved.Should().StartWith("/images/avatars/").And.EndWith(".png");
        second.Data.Image.Should().Be(saved);
        storage.Files.Keys.Should().Equal(saved!);

        await service.DeleteAsync(me);
        storage.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task SinS3LaFotoDePerfilSigueEnLaBaseDeDatos()
    {
        var (db, storage, me) = (Db(), new FakeStorage(remote: false), Guid.NewGuid());
        db.Users.Add(new User { UserId = me, FirstName = "Ana", Email = "ana@x.com", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        await new ProfilePhotoService(db, NullLogger<ProfilePhotoService>.Instance, Store(storage))
            .SaveAsync(me, new SaveProfilePhotoDto { Image = Convert.ToBase64String(Jpg) });
        (await db.Users.AsNoTracking().SingleAsync()).Image.Should().Be(Convert.ToBase64String(Jpg));
        storage.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task CambiarLaFotoDelEquipoBorraLaAnteriorYNoTocarlaLaConserva()
    {
        var (db, storage, id) = (Db(), new FakeStorage(), Guid.NewGuid());
        var store = Store(storage);
        var old = (await store.TryPutAsync(Jpg, "image/jpeg", ImageStore.Teams))!;
        db.Teams.Add(new Team { TeamId = id, CoachId = Guid.NewGuid(), NameTeam = "Córdoba", Status = true, Image = old });
        await db.SaveChangesAsync();
        var repository = new TeamRepository(db, store);

        await repository.UpdateTeamAsync(new RequestUpdateTeamDto { TeamId = id });
        storage.Files.Keys.Should().Equal(old);

        var replacement = (await store.TryPutAsync(Png, "image/png", ImageStore.Teams))!;
        await repository.UpdateTeamAsync(new RequestUpdateTeamDto { TeamId = id, Image = replacement });
        storage.Files.Keys.Should().Equal(replacement);
    }

    [Fact]
    public async Task LaFirmaSeGuardaEnPrivadoYSeEntregaIgualQueAntes()
    {
        var (db, storage, me) = (Db(), new FakeStorage(), Guid.NewGuid());
        var service = new UserSignatureService(db, Store(storage));
        var dataUrl = "data:image/png;base64," + Convert.ToBase64String(Png);

        await service.SaveAsync(me, new SaveUserSignatureDto { ImageDataUrl = dataUrl });

        var row = await db.UserSignatures.AsNoTracking().SingleAsync();
        row.ImageBase64.Should().BeEmpty();
        row.StorageKey.Should().StartWith("/images/private/signatures/");
        (await service.GetAsync(me)).Data.ImageDataUrl.Should().Be(dataUrl);
    }

    [Fact]
    public async Task ElLogoSeEntregaComoDataUrlYSeLeeUnaSolaVez()
    {
        var storage = new FakeStorage();
        var store = Store(storage);
        var path = (await store.TryPutAsync(Png, "image/png", ImageStore.Organizations))!;
        var expected = "data:image/png;base64," + Convert.ToBase64String(Png);
        (await store.DataUrlAsync(path)).Should().Be(expected);
        (await store.DataUrlAsync(path)).Should().Be(expected);
        storage.Reads.Should().Be(1);
    }

    [Theory]
    [InlineData("/images/avatars/a.jpg", true)]
    [InlineData("/9j/4AAQSkZJRg", false)] // un JPG en base64 también empieza por "/"
    [InlineData("https://x.com/images/a.jpg", false)]
    [InlineData(null, false)]
    public void DistingueUnaRutaDeUnaImagenEnBase64(string? value, bool expected) =>
        ImageStore.IsPath(value).Should().Be(expected);
}
