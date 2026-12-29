using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services;
using BocciaCoaching.Services.Feed;
using BocciaCoaching.Services.Geo;
using BocciaCoaching.Services.Notifications;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Imágenes en Amazon S3: fotos de evidencia y publicaciones de la comunidad.</summary>
public class S3FileStorageTests
{
    private static readonly byte[] Jpg = { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };

    private static S3FileStorageService Storage(IAmazonS3 s3)
    {
        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.WebRootPath).Returns(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        return new S3FileStorageService(s3, Options.Create(new StorageOptions { Bucket = "fotos" }),
            new DiskFileStorageService(env.Object, NullLogger<DiskFileStorageService>.Instance),
            NullLogger<S3FileStorageService>.Instance);
    }

    private static IFormFile Upload(byte[] data, string name) =>
        new FormFile(new MemoryStream(data), 0, data.Length, "file", name);

    [Fact]
    public async Task GuardaLaFotoYDevuelveLaMismaRutaDeSiempre()
    {
        PutObjectRequest? sent = null;
        var s3 = new Mock<IAmazonS3>();
        s3.Setup(x => x.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback((PutObjectRequest r, CancellationToken _) => sent = r)
            .ReturnsAsync(new PutObjectResponse());

        var path = await Storage(s3.Object).SaveFileAsync(Upload(Jpg, "foto.PNG"), "sessions/abc");

        // El tipo sale del contenido, no de la extensión que mandó el teléfono.
        path.Should().MatchRegex("^/images/sessions/abc/[0-9a-f]{32}\\.jpg$");
        sent!.BucketName.Should().Be("fotos");
        sent.Key.Should().Be(path.TrimStart('/'));
        sent.ContentType.Should().Be("image/jpeg");
    }

    [Fact]
    public async Task RechazaLoQueNoEsImagenSinLlamarAS3()
    {
        var s3 = new Mock<IAmazonS3>();
        var act = () => Storage(s3.Object).SaveFileAsync(Upload(new byte[20], "foto.jpg"), "sessions/abc");
        await act.Should().ThrowAsync<ArgumentException>();
        s3.Verify(x => x.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SiS3FallaElUsuarioRecibeUnMensajeClaro()
    {
        var s3 = new Mock<IAmazonS3>();
        s3.Setup(x => x.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonServiceException("detalle interno"));
        var act = () => Storage(s3.Object).SaveFileAsync(Upload(Jpg, "foto.jpg"), "sessions/abc");
        (await act.Should().ThrowAsync<FileStorageException>()).Which.Message.Should().NotContain("detalle interno");
    }

    [Fact]
    public async Task UnaFotoQueNoExisteDevuelveNull()
    {
        var s3 = new Mock<IAmazonS3>();
        s3.Setup(x => x.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("no existe") { StatusCode = HttpStatusCode.NotFound });
        (await Storage(s3.Object).OpenAsync("/images/sessions/abc/x.jpg")).Should().BeNull();
    }

    private static (FeedService Feed, ApplicationDbContext Db, Guid Me) Feed(IFileStorageService storage)
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var me = Guid.NewGuid();
        db.Users.Add(new User { UserId = me, FirstName = "Ana", Email = "ana@x.com", CreatedAt = DateTime.UtcNow });
        db.SaveChanges();
        return (new FeedService(db, Mock.Of<INotifier>(), Mock.Of<IGeoCatalog>(), storage), db, me);
    }

    private static CreateFeedPostDto Post() => new()
    {
        Text = "Hola", Audience = "global", Images = new List<string> { Convert.ToBase64String(Jpg) },
    };

    [Fact]
    public async Task LaImagenDeLaComunidadVaAS3YNoALaBaseDeDatos()
    {
        var storage = new Mock<IFileStorageService>();
        storage.Setup(s => s.IsRemote).Returns(true);
        storage.Setup(s => s.SaveImageAsync(It.IsAny<byte[]>(), "image/jpeg", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("/images/feed/p/1.jpg");
        storage.Setup(s => s.OpenAsync("/images/feed/p/1.jpg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new StoredFile(new MemoryStream(Jpg), "image/jpeg", Jpg.Length));
        var (feed, db, me) = Feed(storage.Object);

        await feed.CreateAsync(me, Post());

        var row = await db.FeedPostImages.AsNoTracking().SingleAsync();
        row.StorageKey.Should().Be("/images/feed/p/1.jpg");
        row.Data.Should().BeEmpty();
        (await feed.ImageAsync(row.FeedPostImageId))!.Value.Data.Should().Equal(Jpg);
    }

    [Fact]
    public async Task SinBucketLaImagenDeLaComunidadSigueEnLaBaseDeDatos()
    {
        var (feed, db, me) = Feed(Mock.Of<IFileStorageService>());
        await feed.CreateAsync(me, Post());

        var row = await db.FeedPostImages.AsNoTracking().SingleAsync();
        row.StorageKey.Should().BeNull();
        (await feed.ImageAsync(row.FeedPostImageId))!.Value.Data.Should().Equal(Jpg);
    }

    [Fact]
    public async Task SiS3FallaNoSePublicaNada()
    {
        var storage = new Mock<IFileStorageService>();
        storage.Setup(s => s.IsRemote).Returns(true);
        storage.Setup(s => s.SaveImageAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new FileStorageException("No se pudo guardar la imagen.", new Exception()));
        var (feed, db, me) = Feed(storage.Object);

        await feed.CreateAsync(me, Post());

        (await db.FeedPosts.CountAsync()).Should().Be(0);
        (await db.FeedPostImages.CountAsync()).Should().Be(0);
    }
}
