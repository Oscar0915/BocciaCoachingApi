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
        /// filter: all (para ti) | following | team | regional | national | global | mine | saved. authorId: solo de esa
        /// persona. tag: solo las que llevan esa etiqueta (sin "#").
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<FeedPageDto>>> Feed(
            [FromQuery] string? filter, [FromQuery] Guid? teamId, [FromQuery] Guid? authorId,
            [FromQuery] DateTime? before, [FromQuery] int limit, [FromQuery] string? tag, CancellationToken ct)
            => FromResult(await service.FeedAsync(Me, filter, teamId, authorId, before, limit, ct, tag));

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
            => FromResult(await service.CommentAsync(Me, postId, dto.Text, dto.ParentCommentId, ct, dto.Mentions));

        /// <summary>Borra un comentario (quien lo escribió o el autor de la publicación).</summary>
        [HttpDelete("comments/{commentId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> DeleteComment(Guid commentId, CancellationToken ct)
            => FromResult(await service.DeleteCommentAsync(Me, commentId, IsAdmin, ct));

        /// <summary>Reacciona a un comentario (like, clap, strength, precision, fire) o quita la reacción (kind vacío).</summary>
        [HttpPost("comments/{commentId:guid}/reaction")]
        public async Task<ActionResult<ResponseContract<ReactResultDto>>> ReactComment(Guid commentId, ReactDto dto, CancellationToken ct)
            => FromResult(await service.ReactCommentAsync(Me, commentId, dto.Kind, ct));

        /// <summary>Reporta un comentario (spam, offensive, offtopic, false, privacy u other). Lo revisa un moderador.</summary>
        [HttpPost("comments/{commentId:guid}/report")]
        public async Task<ActionResult<ResponseContract<bool>>> ReportComment(Guid commentId, ReportFeedPostDto dto, CancellationToken ct)
            => FromResult(await service.ReportCommentAsync(Me, commentId, dto, ct));

        /// <summary>Guarda la publicación para verla después (filter=saved). Solo la ve quien la guardó.</summary>
        [HttpPost("posts/{postId:guid}/save")]
        public async Task<ActionResult<ResponseContract<bool>>> Save(Guid postId, CancellationToken ct)
            => FromResult(await service.SaveAsync(Me, postId, true, ct));

        [HttpDelete("posts/{postId:guid}/save")]
        public async Task<ActionResult<ResponseContract<bool>>> Unsave(Guid postId, CancellationToken ct)
            => FromResult(await service.SaveAsync(Me, postId, false, ct));

        /// <summary>
        /// Etiquetas (#). Sin q: las más usadas en los últimos 7 días. Con q: las que empiezan así; con exact=true, solo esa.
        /// </summary>
        [HttpGet("tags")]
        public async Task<ActionResult<ResponseContract<List<FeedTagDto>>>> Tags([FromQuery] string? q, [FromQuery] bool exact, CancellationToken ct)
            => FromResult(await service.TagsAsync(Me, q, exact, ct));

        /// <summary>Personas para mencionar con @ (sin q: a quienes sigues y tu equipo).</summary>
        [HttpGet("mention-suggestions")]
        public async Task<ActionResult<ResponseContract<List<FeedPersonDto>>>> MentionSuggestions([FromQuery] string? q, CancellationToken ct)
            => FromResult(await service.MentionSuggestionsAsync(Me, q, ct));

        /// <summary>
        /// Busca etiquetas, personas y publicaciones (q, mínimo 2 letras). "#texto": solo etiquetas y sus publicaciones;
        /// "@texto": solo personas. before y limit paginan las publicaciones; posts=false las omite (sugerencias al escribir).
        /// </summary>
        [HttpGet("search")]
        public async Task<ActionResult<ResponseContract<FeedSearchDto>>> Search(
            [FromQuery] string? q, [FromQuery] DateTime? before, [FromQuery] int limit, [FromQuery] bool? posts, CancellationToken ct)
            => FromResult(await service.SearchAsync(Me, q, before, limit, ct, posts != false));

        /// <summary>Personas que bloqueaste.</summary>
        [HttpGet("blocks")]
        public async Task<ActionResult<ResponseContract<List<FeedBlockedDto>>>> Blocks(CancellationToken ct)
            => FromResult(await service.BlockedAsync(Me, ct));

        /// <summary>Bloquea: dejan de verse y de seguirse. No se puede bloquear a moderadores ni administradores.</summary>
        [HttpPost("users/{userId:guid}/block")]
        public async Task<ActionResult<ResponseContract<bool>>> Block(Guid userId, CancellationToken ct)
            => FromResult(await service.BlockAsync(Me, userId, true, ct));

        [HttpDelete("users/{userId:guid}/block")]
        public async Task<ActionResult<ResponseContract<bool>>> Unblock(Guid userId, CancellationToken ct)
            => FromResult(await service.BlockAsync(Me, userId, false, ct));

        /// <summary>Reporta una publicación (spam, offensive, offtopic, false, privacy u other).</summary>
        [HttpPost("posts/{postId:guid}/report")]
        public async Task<ActionResult<ResponseContract<bool>>> Report(Guid postId, ReportFeedPostDto dto, CancellationToken ct)
            => FromResult(await service.ReportAsync(Me, postId, dto, ct));

        /// <summary>Perfil público: seguidores, seguidos y si lo sigues.</summary>
        [HttpGet("users/{userId:guid}")]
        public async Task<ActionResult<ResponseContract<FeedProfileDto>>> Profile(Guid userId, CancellationToken ct)
            => FromResult(await service.ProfileAsync(Me, userId, ct));

        /// <summary>
        /// Presentación, logros y experiencia del perfil. Solo trae lo que el lector puede ver según la
        /// visibilidad que eligió el dueño (todos, seguidores, su equipo o solo él).
        /// </summary>
        [HttpGet("users/{userId:guid}/about")]
        public async Task<ActionResult<ResponseContract<CommunityAboutDto>>> About(Guid userId, CancellationToken ct)
            => FromResult(await service.AboutAsync(Me, userId, ct));

        /// <summary>Guarda la presentación propia (titular, biografía, datos rápidos y su visibilidad).</summary>
        [HttpPut("me/about")]
        public async Task<ActionResult<ResponseContract<CommunityAboutDto>>> UpdateIntro(UpdateCommunityIntroDto dto, CancellationToken ct)
            => FromResult(await service.UpdateIntroAsync(Me, dto, ct));

        /// <summary>Agrega un logro (kind = achievement) o una experiencia (kind = experience).</summary>
        [HttpPost("me/about/items")]
        public async Task<ActionResult<ResponseContract<CommunityAboutDto>>> AddItem(SaveCommunityItemDto dto, CancellationToken ct)
            => FromResult(await service.SaveItemAsync(Me, null, dto, ct));

        [HttpPut("me/about/items/{itemId:guid}")]
        public async Task<ActionResult<ResponseContract<CommunityAboutDto>>> UpdateItem(Guid itemId, SaveCommunityItemDto dto, CancellationToken ct)
            => FromResult(await service.SaveItemAsync(Me, itemId, dto, ct));

        [HttpDelete("me/about/items/{itemId:guid}")]
        public async Task<ActionResult<ResponseContract<CommunityAboutDto>>> DeleteItem(Guid itemId, CancellationToken ct)
            => FromResult(await service.DeleteItemAsync(Me, itemId, ct));

        /// <summary>Quién ve "Logros de mis deportistas" (public, followers, team o private).</summary>
        [HttpPut("me/about/athletes")]
        public async Task<ActionResult<ResponseContract<CommunityAboutDto>>> AthletesVisibility(CommunityVisibilityDto dto, CancellationToken ct)
            => FromResult(await service.SetAthletesVisibilityAsync(Me, dto.Visibility, ct));

        /// <summary>Muestra u oculta en el perfil propio un logro en el que un deportista lo marcó como entrenador.</summary>
        [HttpPut("me/about/athletes/{achievementId:guid}")]
        public async Task<ActionResult<ResponseContract<CommunityAboutDto>>> ShowAthleteAchievement(Guid achievementId, CommunityShowDto dto, CancellationToken ct)
            => FromResult(await service.ShowAthleteAchievementAsync(Me, achievementId, dto.Show, ct));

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
    /// <summary>
    /// ES: Moderación de la comunidad en el back office (administradores y moderadores): cola de publicaciones
    /// por revisar, reportes, ocultar o restaurar e historial de moderación.
    /// </summary>
    [Route("api/v1/admin/feed")]
    [Tags("Back office · Comunidad")]
    [Authorize(Roles = AuthRoles.Moderation)]
    public sealed class AdminFeedController(IFeedService service) : ApiControllerBase
    {
        /// <summary>
        /// Cola de moderación. status: pending (público sin revisar y reportadas, por defecto) | reported | hidden | reviewed | all.
        /// audience: global | national | regional | team | followers. q: texto.
        /// </summary>
        [HttpGet("queue")]
        public async Task<ActionResult<ResponseContract<PagedResult<AdminFeedItemDto>>>> Queue(
            [FromQuery] string? status, [FromQuery] string? audience, [FromQuery] string? q, [FromQuery] PageQuery page, CancellationToken ct)
            => FromResult(await service.QueueAsync(status, audience, q, page, ct));

        /// <summary>Conteos para la cabecera: pendientes, reportadas, ocultas y revisadas en 24 h.</summary>
        [HttpGet("summary")]
        public async Task<ActionResult<ResponseContract<AdminFeedSummaryDto>>> Summary(CancellationToken ct)
            => FromResult(await service.SummaryAsync(ct));

        /// <summary>Publicaciones reportadas (versión anterior de la cola). status: open | hidden | all.</summary>
        [HttpGet("reports")]
        public async Task<ActionResult<ResponseContract<List<AdminFeedReportDto>>>> Reports([FromQuery] string? status, CancellationToken ct)
            => FromResult(await service.AdminReportsAsync(status, ct));

        /// <summary>Aprueba, oculta (con motivo), restaura o descarta los reportes de una publicación.</summary>
        [HttpPost("posts/{postId:guid}/moderate")]
        public async Task<ActionResult<ResponseContract<FeedPostDto>>> Moderate(Guid postId, AdminFeedModerateDto dto, CancellationToken ct)
            => FromResult(await service.AdminModerateAsync(User.GetUserId(), postId, dto, ct));

        /// <summary>Comentarios por moderar. status: reported (con reportes abiertos, por defecto) | hidden. q: texto.</summary>
        [HttpGet("comments")]
        public async Task<ActionResult<ResponseContract<PagedResult<AdminFeedCommentDto>>>> Comments(
            [FromQuery] string? status, [FromQuery] string? q, [FromQuery] PageQuery page, CancellationToken ct)
            => FromResult(await service.CommentQueueAsync(status, q, page, ct));

        /// <summary>Oculta (con motivo), restaura o descarta los reportes de un comentario.</summary>
        [HttpPost("comments/{commentId:guid}/moderate")]
        public async Task<ActionResult<ResponseContract<AdminFeedCommentDto>>> ModerateComment(Guid commentId, AdminFeedModerateDto dto, CancellationToken ct)
            => FromResult(await service.AdminModerateCommentAsync(User.GetUserId(), commentId, dto, ct));

        /// <summary>Historial de moderación (opcional: de un moderador).</summary>
        [HttpGet("log")]
        public async Task<ActionResult<ResponseContract<PagedResult<AdminFeedLogDto>>>> Log(
            [FromQuery] Guid? moderatorId, [FromQuery] PageQuery page, CancellationToken ct)
            => FromResult(await service.LogAsync(moderatorId, page, ct));

        /// <summary>Elimina la publicación (solo administradores).</summary>
        [HttpDelete("posts/{postId:guid}")]
        [Authorize(Roles = AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid postId, CancellationToken ct)
            => FromResult(await service.AdminDeleteAsync(User.GetUserId(), postId, ct));
    }

    /// <summary>ES: Quiénes moderan la comunidad (solo administradores).</summary>
    [Route("api/v1/admin/moderators")]
    [Tags("Back office · Comunidad")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminModeratorsController(IFeedService service) : ApiControllerBase
    {
        /// <summary>Moderadores con su actividad (revisadas, ocultas, últimos 30 días).</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<FeedModeratorDto>>>> List(CancellationToken ct)
            => FromResult(await service.ModeratorsAsync(ct));

        /// <summary>Da el rol de moderador a un usuario existente.</summary>
        [HttpPost]
        public async Task<ActionResult<ResponseContract<List<FeedModeratorDto>>>> Add(AddFeedModeratorDto dto, CancellationToken ct)
            => FromResult(await service.AddModeratorAsync(User.GetUserId(), dto.UserId, ct));

        /// <summary>Quita el rol de moderador.</summary>
        [HttpDelete("{userId:guid}")]
        public async Task<ActionResult<ResponseContract<List<FeedModeratorDto>>>> Remove(Guid userId, CancellationToken ct)
            => FromResult(await service.RemoveModeratorAsync(User.GetUserId(), userId, ct));
    }
}
