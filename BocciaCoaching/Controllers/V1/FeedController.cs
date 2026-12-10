using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Feed;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Feed de la comunidad: publicaciones con texto e imágenes, alcance (global, nacional, regional,
    /// equipo o seguidores), reacciones, comentarios, reportes y seguidores.
    /// </summary>
    [Route("api/v1/feed")]
    [Tags("Comunidad")]
    [Authorize]
    public sealed class FeedController(IFeedService service) : ApiControllerBase
    {
        private Guid Me => User.GetUserId();
        private bool IsAdmin => User.IsInRole(AuthRoles.Admin);

        /// <summary>
        /// Publicaciones visibles, de la más reciente a la más antigua.
        /// filter: all (para ti) | following | team | regional | national | global | mine. authorId: solo de esa persona.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<FeedPageDto>>> Feed(
            [FromQuery] string? filter, [FromQuery] Guid? teamId, [FromQuery] Guid? authorId,
            [FromQuery] DateTime? before, [FromQuery] int limit, CancellationToken ct)
            => FromResult(await service.FeedAsync(Me, filter, teamId, authorId, before, limit, ct));

        /// <summary>Alcances disponibles para publicar (país, región y equipos del usuario).</summary>
        [HttpGet("compose-options")]
        public async Task<ActionResult<ResponseContract<FeedComposeOptionsDto>>> ComposeOptions(CancellationToken ct)
            => FromResult(await service.ComposeOptionsAsync(Me, ct));

        [HttpGet("posts/{postId:guid}")]
        public async Task<ActionResult<ResponseContract<FeedPostDto>>> Get(Guid postId, CancellationToken ct)
            => FromResult(await service.GetAsync(Me, postId, ct));

        /// <summary>Publica texto y hasta 4 imágenes (data URL, máximo 3 MB cada una).</summary>
        [HttpPost("posts")]
        [RequestSizeLimit(20_000_000)]
        public async Task<ActionResult<ResponseContract<FeedPostDto>>> Create(CreateFeedPostDto dto, CancellationToken ct)
            => FromResult(await service.CreateAsync(Me, dto, ct));

        /// <summary>Edita el texto o el alcance (solo quien publicó).</summary>
        [HttpPut("posts/{postId:guid}")]
        public async Task<ActionResult<ResponseContract<FeedPostDto>>> Update(Guid postId, UpdateFeedPostDto dto, CancellationToken ct)
            => FromResult(await service.UpdateAsync(Me, postId, dto, ct));

        [HttpDelete("posts/{postId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid postId, CancellationToken ct)
            => FromResult(await service.DeleteAsync(Me, postId, IsAdmin, ct));

        /// <summary>Imagen de una publicación (el id no se puede adivinar; se sirve con caché).</summary>
        [HttpGet("images/{imageId:guid}")]
        [AllowAnonymous]
        public async Task<IActionResult> Image(Guid imageId, CancellationToken ct)
        {
            var img = await service.ImageAsync(imageId, ct);
            if (img == null) return NotFound();
            Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return File(img.Value.Data, img.Value.ContentType);
        }

        /// <summary>Reacciona (like, clap, strength, precision, fire) o quita la reacción (kind vacío).</summary>
        [HttpPost("posts/{postId:guid}/reaction")]
        public async Task<ActionResult<ResponseContract<ReactResultDto>>> React(Guid postId, ReactDto dto, CancellationToken ct)
            => FromResult(await service.ReactAsync(Me, postId, dto.Kind, ct));

        [HttpGet("posts/{postId:guid}/comments")]
        public async Task<ActionResult<ResponseContract<List<FeedCommentDto>>>> Comments(Guid postId, CancellationToken ct)
            => FromResult(await service.CommentsAsync(Me, postId, ct));

        [HttpPost("posts/{postId:guid}/comments")]
        public async Task<ActionResult<ResponseContract<FeedCommentDto>>> Comment(Guid postId, PostFeedCommentDto dto, CancellationToken ct)
            => FromResult(await service.CommentAsync(Me, postId, dto.Text, dto.ParentCommentId, ct));

        /// <summary>Borra un comentario (quien lo escribió o el autor de la publicación).</summary>
        [HttpDelete("comments/{commentId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> DeleteComment(Guid commentId, CancellationToken ct)
            => FromResult(await service.DeleteCommentAsync(Me, commentId, IsAdmin, ct));

        /// <summary>Reacciona a un comentario (like, clap, strength, precision, fire) o quita la reacción (kind vacío).</summary>
        [HttpPost("comments/{commentId:guid}/reaction")]
        public async Task<ActionResult<ResponseContract<ReactResultDto>>> ReactComment(Guid commentId, ReactDto dto, CancellationToken ct)
            => FromResult(await service.ReactCommentAsync(Me, commentId, dto.Kind, ct));

        /// <summary>Reporta una publicación (spam, offensive, false, privacy u other).</summary>
        [HttpPost("posts/{postId:guid}/report")]
        public async Task<ActionResult<ResponseContract<bool>>> Report(Guid postId, ReportFeedPostDto dto, CancellationToken ct)
            => FromResult(await service.ReportAsync(Me, postId, dto, ct));

        /// <summary>Perfil público: seguidores, seguidos y si lo sigues.</summary>
        [HttpGet("users/{userId:guid}")]
        public async Task<ActionResult<ResponseContract<FeedProfileDto>>> Profile(Guid userId, CancellationToken ct)
            => FromResult(await service.ProfileAsync(Me, userId, ct));

        [HttpPost("users/{userId:guid}/follow")]
        public async Task<ActionResult<ResponseContract<FeedProfileDto>>> Follow(Guid userId, CancellationToken ct)
            => FromResult(await service.FollowAsync(Me, userId, true, ct));

        [HttpDelete("users/{userId:guid}/follow")]
        public async Task<ActionResult<ResponseContract<FeedProfileDto>>> Unfollow(Guid userId, CancellationToken ct)
            => FromResult(await service.FollowAsync(Me, userId, false, ct));

        [HttpGet("users/{userId:guid}/followers")]
        public async Task<ActionResult<ResponseContract<List<FeedPersonDto>>>> Followers(Guid userId, CancellationToken ct)
            => FromResult(await service.FollowListAsync(Me, userId, true, ct));

        [HttpGet("users/{userId:guid}/following")]
        public async Task<ActionResult<ResponseContract<List<FeedPersonDto>>>> Following(Guid userId, CancellationToken ct)
            => FromResult(await service.FollowListAsync(Me, userId, false, ct));

        /// <summary>Busca personas por nombre (q, mínimo 2 letras); sin q, sugerencias para seguir.</summary>
        [HttpGet("people")]
        public async Task<ActionResult<ResponseContract<List<FeedPersonDto>>>> People([FromQuery] string? q, CancellationToken ct)
            => FromResult(await service.PeopleAsync(Me, q, ct));
    }
}

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>ES: Moderación del feed en el back office: publicaciones reportadas.</summary>
    [Route("api/v1/admin/feed")]
    [Tags("Back office · Comunidad")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminFeedController(IFeedService service) : ApiControllerBase
    {
        /// <summary>Publicaciones reportadas. status: open (por defecto) | hidden | all.</summary>
        [HttpGet("reports")]
        public async Task<ActionResult<ResponseContract<List<AdminFeedReportDto>>>> Reports([FromQuery] string? status, CancellationToken ct)
            => FromResult(await service.AdminReportsAsync(status, ct));

        /// <summary>Oculta, restaura o descarta los reportes de una publicación.</summary>
        [HttpPost("posts/{postId:guid}/moderate")]
        public async Task<ActionResult<ResponseContract<FeedPostDto>>> Moderate(Guid postId, AdminFeedModerateDto dto, CancellationToken ct)
            => FromResult(await service.AdminModerateAsync(User.GetUserId(), postId, dto, ct));

        [HttpDelete("posts/{postId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid postId, CancellationToken ct)
            => FromResult(await service.DeleteAsync(User.GetUserId(), postId, true, ct));
    }
}
