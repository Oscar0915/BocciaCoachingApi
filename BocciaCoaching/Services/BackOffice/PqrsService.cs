using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.BackOffice;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BocciaCoaching.Services.BackOffice
{
    public interface IPqrsService
    {
        // Solicitante
        Task<ResponseContract<PqrsDetailDto>> CreateAsync(Guid requesterId, CreatePqrsDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<PagedResult<PqrsListItemDto>>> GetMineAsync(Guid requesterId, MyPqrsQuery query, CancellationToken cancellationToken = default);
        Task<ResponseContract<PqrsDetailDto>> GetMineByIdAsync(Guid requesterId, Guid pqrsId, CancellationToken cancellationToken = default);
        Task<ResponseContract<PqrsDetailDto>> CommentAsRequesterAsync(Guid requesterId, Guid pqrsId, PqrsMessageDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<PqrsDetailDto>> ReopenAsync(Guid requesterId, Guid pqrsId, PqrsMessageDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<PqrsDetailDto>> CloseMineAsync(Guid requesterId, Guid pqrsId, CancellationToken cancellationToken = default);

        // Back office
        Task<ResponseContract<PagedResult<PqrsListItemDto>>> SearchAsync(PqrsQuery query, CancellationToken cancellationToken = default);
        Task<ResponseContract<PqrsDetailDto>> GetAsync(Guid pqrsId, CancellationToken cancellationToken = default);
        Task<ResponseContract<PqrsDetailDto>> AssignAsync(Guid actorId, Guid pqrsId, AssignCaseDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<PqrsDetailDto>> ChangeStatusAsync(Guid actorId, Guid pqrsId, PqrsChangeStatusDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<PqrsDetailDto>> RespondAsync(Guid actorId, Guid pqrsId, PqrsRespondDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<PqrsDetailDto>> CommentAsStaffAsync(Guid actorId, Guid pqrsId, PqrsStaffCommentDto dto, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// ES: PQRS (peticiones, quejas, reclamos y sugerencias).
    /// - Radicado consecutivo anual: PQRS-2026-000001.
    /// - Vencimiento en días hábiles de Colombia (por defecto 15, Ley 1755 de 2015), contados desde el día
    ///   siguiente a la radicación.
    /// - Flujo: Radicada → EnTramite → Respondida → Cerrada. El solicitante puede reabrir una respondida.
    /// - Todo cambio queda en el historial (<see cref="PqrsEvent"/>); las notas internas no las ve el solicitante.
    /// </summary>
    public sealed class PqrsService(
        ApplicationDbContext context,
        ICaseSequenceRepository sequences,
        BackOfficeNotifier notifier,
        BackOfficeClock clock,
        IOptions<BackOfficeOptions> options,
        ILogger<PqrsService> logger) : IPqrsService
    {
        private const string NotFoundMessage = "La PQRS no existe.";
        private const string ClosedMessage = "La PQRS está cerrada.";

        /// <summary>Transiciones permitidas desde el back office (Respondida solo se alcanza con /respond).</summary>
        private static readonly Dictionary<PqrsStatus, PqrsStatus[]> StaffTransitions = new()
        {
            [PqrsStatus.Radicada] = [PqrsStatus.EnTramite, PqrsStatus.Cerrada],
            [PqrsStatus.EnTramite] = [PqrsStatus.Cerrada],
            [PqrsStatus.Respondida] = [PqrsStatus.EnTramite, PqrsStatus.Cerrada],
            [PqrsStatus.Cerrada] = [PqrsStatus.EnTramite]
        };

        // ======================= Solicitante =======================

        public async Task<ResponseContract<PqrsDetailDto>> CreateAsync(Guid requesterId, CreatePqrsDto dto, CancellationToken cancellationToken = default)
        {
            var requester = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == requesterId, cancellationToken);
            if (requester is null)
                return ResponseContract<PqrsDetailDto>.Unauthorized("Usuario no válido.");

            var type = dto.Type!.Value;
            var now = clock.UtcNow;
            var today = clock.LocalToday;

            var pqrs = new Pqrs
            {
                PqrsId = Guid.NewGuid(),
                FilingNumber = await sequences.NextNumberAsync("PQRS", today.Year, cancellationToken),
                Type = type,
                Status = PqrsStatus.Radicada,
                Subject = dto.Subject.Trim(),
                Description = dto.Description.Trim(),
                RequesterId = requesterId,
                DueDate = ColombianCalendar.AddBusinessDays(today, options.Value.BusinessDaysFor(type)),
                CreatedAt = now,
                Events = new List<PqrsEvent>
                {
                    new() { PqrsEventId = Guid.NewGuid(), Type = PqrsEventType.Created, ToStatus = PqrsStatus.Radicada, AuthorId = requesterId, CreatedAt = now }
                }
            };

            context.Pqrs.Add(pqrs);
            await context.SaveChangesAsync(cancellationToken);
            logger.LogInformation("PQRS {FilingNumber} radicada por {UserId}", pqrs.FilingNumber, requesterId);

            await notifier.PqrsFiledAsync(pqrs, requester.Email, requester.FirstName);
            await notifier.PqrsTeamAlertAsync(pqrs);

            return ResponseContract<PqrsDetailDto>.Created((await LoadDetailAsync(pqrs.PqrsId, forStaff: false, cancellationToken))!,
                $"PQRS radicada con el número {pqrs.FilingNumber}");
        }

        public async Task<ResponseContract<PagedResult<PqrsListItemDto>>> GetMineAsync(Guid requesterId, MyPqrsQuery query, CancellationToken cancellationToken = default)
        {
            var source = context.Pqrs.AsNoTracking().Where(p => p.RequesterId == requesterId);
            if (query.Status is { } status)
                source = source.Where(p => p.Status == status);

            return ResponseContract<PagedResult<PqrsListItemDto>>.Ok(await PageAsync(source, query, forStaff: false, cancellationToken));
        }

        public async Task<ResponseContract<PqrsDetailDto>> GetMineByIdAsync(Guid requesterId, Guid pqrsId, CancellationToken cancellationToken = default)
        {
            var detail = await LoadDetailAsync(pqrsId, forStaff: false, cancellationToken);
            return detail is null || detail.RequesterId != requesterId
                ? ResponseContract<PqrsDetailDto>.NotFound(NotFoundMessage)
                : ResponseContract<PqrsDetailDto>.Ok(detail);
        }

        public async Task<ResponseContract<PqrsDetailDto>> CommentAsRequesterAsync(Guid requesterId, Guid pqrsId, PqrsMessageDto dto, CancellationToken cancellationToken = default)
        {
            var pqrs = await context.Pqrs.FirstOrDefaultAsync(p => p.PqrsId == pqrsId && p.RequesterId == requesterId, cancellationToken);
            if (pqrs is null)
                return ResponseContract<PqrsDetailDto>.NotFound(NotFoundMessage);
            if (pqrs.Status == PqrsStatus.Cerrada)
                return ResponseContract<PqrsDetailDto>.Conflict(ClosedMessage);

            AddEvent(pqrs, PqrsEventType.Comment, requesterId, dto.Message.Trim());
            await context.SaveChangesAsync(cancellationToken);
            return await DetailResultAsync(pqrsId, false, "Comentario agregado", cancellationToken);
        }

        public async Task<ResponseContract<PqrsDetailDto>> ReopenAsync(Guid requesterId, Guid pqrsId, PqrsMessageDto dto, CancellationToken cancellationToken = default)
        {
            var pqrs = await context.Pqrs.Include(p => p.Requester).FirstOrDefaultAsync(p => p.PqrsId == pqrsId && p.RequesterId == requesterId, cancellationToken);
            if (pqrs is null)
                return ResponseContract<PqrsDetailDto>.NotFound(NotFoundMessage);
            if (pqrs.Status != PqrsStatus.Respondida)
                return ResponseContract<PqrsDetailDto>.Conflict("Solo puedes reabrir una PQRS que ya fue respondida.");

            ChangeStatus(pqrs, PqrsStatus.EnTramite, requesterId, dto.Message.Trim(), PqrsEventType.Reopened);
            await context.SaveChangesAsync(cancellationToken);
            await notifier.PqrsTeamAlertAsync(pqrs);
            return await DetailResultAsync(pqrsId, false, "PQRS reabierta", cancellationToken);
        }

        public async Task<ResponseContract<PqrsDetailDto>> CloseMineAsync(Guid requesterId, Guid pqrsId, CancellationToken cancellationToken = default)
        {
            var pqrs = await context.Pqrs.FirstOrDefaultAsync(p => p.PqrsId == pqrsId && p.RequesterId == requesterId, cancellationToken);
            if (pqrs is null)
                return ResponseContract<PqrsDetailDto>.NotFound(NotFoundMessage);
            if (pqrs.Status == PqrsStatus.Cerrada)
                return ResponseContract<PqrsDetailDto>.Conflict(ClosedMessage);

            ChangeStatus(pqrs, PqrsStatus.Cerrada, requesterId, "Cerrada por el solicitante");
            await context.SaveChangesAsync(cancellationToken);
            return await DetailResultAsync(pqrsId, false, "PQRS cerrada", cancellationToken);
        }

        // ======================= Back office =======================

        public async Task<ResponseContract<PagedResult<PqrsListItemDto>>> SearchAsync(PqrsQuery query, CancellationToken cancellationToken = default)
        {
            var today = clock.LocalToday;
            var source = context.Pqrs.AsNoTracking().AsQueryable();

            if (query.Status is { } status) source = source.Where(p => p.Status == status);
            if (query.Type is { } type) source = source.Where(p => p.Type == type);
            if (query.AssignedToId is { } assignee) source = source.Where(p => p.AssignedToId == assignee);
            if (query.Unassigned == true) source = source.Where(p => p.AssignedToId == null);
            if (query.OpenOnly == true) source = source.Where(p => p.Status == PqrsStatus.Radicada || p.Status == PqrsStatus.EnTramite);
            if (query.Overdue == true)
                source = source.Where(p => (p.Status == PqrsStatus.Radicada || p.Status == PqrsStatus.EnTramite) && p.DueDate < today);

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim();
                source = source.Where(p => p.FilingNumber.Contains(term) || p.Subject.Contains(term)
                                           || p.Requester!.FirstName!.Contains(term) || p.Requester!.LastName!.Contains(term)
                                           || p.Requester!.Email!.Contains(term));
            }

            return ResponseContract<PagedResult<PqrsListItemDto>>.Ok(await PageAsync(source, query, forStaff: true, cancellationToken));
        }

        public async Task<ResponseContract<PqrsDetailDto>> GetAsync(Guid pqrsId, CancellationToken cancellationToken = default)
            => await DetailResultAsync(pqrsId, true, "Operación exitosa", cancellationToken);

        public async Task<ResponseContract<PqrsDetailDto>> AssignAsync(Guid actorId, Guid pqrsId, AssignCaseDto dto, CancellationToken cancellationToken = default)
        {
            var pqrs = await context.Pqrs.Include(p => p.Requester).FirstOrDefaultAsync(p => p.PqrsId == pqrsId, cancellationToken);
            if (pqrs is null)
                return ResponseContract<PqrsDetailDto>.NotFound(NotFoundMessage);
            if (pqrs.Status == PqrsStatus.Cerrada)
                return ResponseContract<PqrsDetailDto>.Conflict(ClosedMessage);

            string? assigneeName = null;
            if (dto.AssignedToId is { } assigneeId)
            {
                if (!await context.IsActiveStaffAsync(assigneeId, cancellationToken))
                    return ResponseContract<PqrsDetailDto>.Invalid("Solo se puede asignar a usuarios activos con rol Admin o Support.");
                var assignee = await context.Users.AsNoTracking().FirstAsync(u => u.UserId == assigneeId, cancellationToken);
                assigneeName = StaffQueries.FullName(assignee);
            }

            pqrs.AssignedToId = dto.AssignedToId;
            AddEvent(pqrs, PqrsEventType.Assigned, actorId, assigneeName is null ? "Sin asignar" : $"Asignada a {assigneeName}", isInternal: true);

            var notify = false;
            if (dto.AssignedToId is not null && pqrs.Status == PqrsStatus.Radicada)
            {
                ChangeStatus(pqrs, PqrsStatus.EnTramite, actorId, null);
                notify = true;
            }

            await context.SaveChangesAsync(cancellationToken);
            if (notify)
                await notifier.PqrsStatusChangedAsync(pqrs, pqrs.Requester?.Email, pqrs.Requester?.FirstName);

            return await DetailResultAsync(pqrsId, true, "Asignación actualizada", cancellationToken);
        }

        public async Task<ResponseContract<PqrsDetailDto>> ChangeStatusAsync(Guid actorId, Guid pqrsId, PqrsChangeStatusDto dto, CancellationToken cancellationToken = default)
        {
            var pqrs = await context.Pqrs.Include(p => p.Requester).FirstOrDefaultAsync(p => p.PqrsId == pqrsId, cancellationToken);
            if (pqrs is null)
                return ResponseContract<PqrsDetailDto>.NotFound(NotFoundMessage);

            var target = dto.Status!.Value;
            if (target == PqrsStatus.Respondida)
                return ResponseContract<PqrsDetailDto>.Invalid("Para responder usa el endpoint /respond con el texto de la respuesta.");
            if (!StaffTransitions[pqrs.Status].Contains(target))
                return ResponseContract<PqrsDetailDto>.Conflict($"No se puede pasar de {pqrs.Status} a {target}.");

            ChangeStatus(pqrs, target, actorId, dto.Message?.Trim(),
                pqrs.Status is PqrsStatus.Respondida or PqrsStatus.Cerrada && target == PqrsStatus.EnTramite ? PqrsEventType.Reopened : PqrsEventType.StatusChanged);
            await context.SaveChangesAsync(cancellationToken);
            await notifier.PqrsStatusChangedAsync(pqrs, pqrs.Requester?.Email, pqrs.Requester?.FirstName);

            return await DetailResultAsync(pqrsId, true, "Estado actualizado", cancellationToken);
        }

        public async Task<ResponseContract<PqrsDetailDto>> RespondAsync(Guid actorId, Guid pqrsId, PqrsRespondDto dto, CancellationToken cancellationToken = default)
        {
            var pqrs = await context.Pqrs.Include(p => p.Requester).FirstOrDefaultAsync(p => p.PqrsId == pqrsId, cancellationToken);
            if (pqrs is null)
                return ResponseContract<PqrsDetailDto>.NotFound(NotFoundMessage);
            if (pqrs.Status is not (PqrsStatus.Radicada or PqrsStatus.EnTramite))
                return ResponseContract<PqrsDetailDto>.Conflict("Solo se pueden responder PQRS radicadas o en trámite.");

            var response = dto.Response.Trim();
            pqrs.Response = response;
            pqrs.RespondedById = actorId;
            pqrs.RespondedAt = clock.UtcNow;
            pqrs.AssignedToId ??= actorId;
            ChangeStatus(pqrs, PqrsStatus.Respondida, actorId, response, PqrsEventType.Responded);

            await context.SaveChangesAsync(cancellationToken);
            logger.LogInformation("PQRS {FilingNumber} respondida por {ActorId}", pqrs.FilingNumber, actorId);
            await notifier.PqrsRespondedAsync(pqrs, pqrs.Requester?.Email, pqrs.Requester?.FirstName);

            return await DetailResultAsync(pqrsId, true, "Respuesta enviada al solicitante", cancellationToken);
        }

        public async Task<ResponseContract<PqrsDetailDto>> CommentAsStaffAsync(Guid actorId, Guid pqrsId, PqrsStaffCommentDto dto, CancellationToken cancellationToken = default)
        {
            var pqrs = await context.Pqrs.FirstOrDefaultAsync(p => p.PqrsId == pqrsId, cancellationToken);
            if (pqrs is null)
                return ResponseContract<PqrsDetailDto>.NotFound(NotFoundMessage);

            AddEvent(pqrs, dto.IsInternal ? PqrsEventType.InternalNote : PqrsEventType.Comment, actorId, dto.Message.Trim(), dto.IsInternal);
            await context.SaveChangesAsync(cancellationToken);
            return await DetailResultAsync(pqrsId, true, dto.IsInternal ? "Nota interna agregada" : "Comentario agregado", cancellationToken);
        }

        // ======================= helpers =======================

        private void ChangeStatus(Pqrs pqrs, PqrsStatus target, Guid actorId, string? message, PqrsEventType eventType = PqrsEventType.StatusChanged)
        {
            var now = clock.UtcNow;
            context.PqrsEvents.Add(new PqrsEvent
            {
                PqrsEventId = Guid.NewGuid(), PqrsId = pqrs.PqrsId, Type = eventType,
                FromStatus = pqrs.Status, ToStatus = target, Message = message, AuthorId = actorId, CreatedAt = now
            });

            pqrs.Status = target;
            pqrs.UpdatedAt = now;
            pqrs.ClosedAt = target == PqrsStatus.Cerrada ? now : null;
        }

        private void AddEvent(Pqrs pqrs, PqrsEventType type, Guid actorId, string? message, bool isInternal = false)
        {
            var now = clock.UtcNow;
            context.PqrsEvents.Add(new PqrsEvent
            {
                PqrsEventId = Guid.NewGuid(), PqrsId = pqrs.PqrsId, Type = type,
                Message = message, IsInternal = isInternal, AuthorId = actorId, CreatedAt = now
            });
            pqrs.UpdatedAt = now;
        }

        private async Task<ResponseContract<PqrsDetailDto>> DetailResultAsync(Guid pqrsId, bool forStaff, string message, CancellationToken cancellationToken)
        {
            var detail = await LoadDetailAsync(pqrsId, forStaff, cancellationToken);
            return detail is null
                ? ResponseContract<PqrsDetailDto>.NotFound(NotFoundMessage)
                : ResponseContract<PqrsDetailDto>.Ok(detail, message);
        }

        private async Task<PagedResult<PqrsListItemDto>> PageAsync(IQueryable<Pqrs> source, PageQuery query, bool forStaff, CancellationToken cancellationToken)
        {
            var total = await source.CountAsync(cancellationToken);
            var rows = await source
                .OrderByDescending(p => p.CreatedAt)
                .Skip(query.Skip).Take(query.PageSize)
                .Select(p => new
                {
                    Pqrs = p,
                    RequesterFirst = p.Requester!.FirstName, RequesterLast = p.Requester!.LastName,
                    AssigneeFirst = p.AssignedTo!.FirstName, AssigneeLast = p.AssignedTo!.LastName
                })
                .ToListAsync(cancellationToken);

            var today = clock.LocalToday;
            return new PagedResult<PqrsListItemDto>
            {
                Page = query.Page,
                PageSize = query.PageSize,
                TotalItems = total,
                Items = rows.Select(r =>
                {
                    var item = new PqrsListItemDto();
                    Fill(item, r.Pqrs, today);
                    item.RequesterName = $"{r.RequesterFirst} {r.RequesterLast}".Trim();
                    if (forStaff && r.Pqrs.AssignedToId is not null)
                        item.AssignedToName = $"{r.AssigneeFirst} {r.AssigneeLast}".Trim();
                    if (!forStaff)
                        item.AssignedToId = null;
                    return item;
                }).ToList()
            };
        }

        private async Task<PqrsDetailDto?> LoadDetailAsync(Guid pqrsId, bool forStaff, CancellationToken cancellationToken)
        {
            var pqrs = await context.Pqrs.AsNoTracking()
                .Include(p => p.Requester)
                .Include(p => p.AssignedTo)
                .FirstOrDefaultAsync(p => p.PqrsId == pqrsId, cancellationToken);
            if (pqrs is null)
                return null;

            var events = await context.PqrsEvents.AsNoTracking()
                .Where(e => e.PqrsId == pqrsId && (forStaff || !e.IsInternal))
                .OrderBy(e => e.CreatedAt)
                .Select(e => new { Event = e, e.Author!.FirstName, e.Author!.LastName })
                .ToListAsync(cancellationToken);

            var detail = new PqrsDetailDto
            {
                Description = pqrs.Description,
                RequesterId = pqrs.RequesterId,
                RequesterName = StaffQueries.FullName(pqrs.Requester),
                RequesterEmail = forStaff ? pqrs.Requester?.Email : null,
                Response = pqrs.Response,
                ClosedAt = pqrs.ClosedAt,
                UpdatedAt = pqrs.UpdatedAt,
                AssignedToName = forStaff ? StaffQueries.FullName(pqrs.AssignedTo) : null,
                Events = events.Select(x =>
                {
                    var fromRequester = x.Event.AuthorId == pqrs.RequesterId;
                    return new PqrsEventDto
                    {
                        PqrsEventId = x.Event.PqrsEventId,
                        Type = x.Event.Type,
                        FromStatus = x.Event.FromStatus,
                        ToStatus = x.Event.ToStatus,
                        Message = x.Event.Message,
                        IsInternal = x.Event.IsInternal,
                        IsFromRequester = fromRequester,
                        // El solicitante ve "Equipo de soporte" en lugar del nombre del funcionario.
                        AuthorName = fromRequester || forStaff ? $"{x.FirstName} {x.LastName}".Trim() : "Equipo de soporte",
                        CreatedAt = x.Event.CreatedAt
                    };
                }).ToList()
            };

            Fill(detail, pqrs, clock.LocalToday);
            if (!forStaff)
                detail.AssignedToId = null;
            return detail;
        }

        private static void Fill(PqrsListItemDto item, Pqrs pqrs, DateTime today)
        {
            var open = pqrs.Status is PqrsStatus.Radicada or PqrsStatus.EnTramite;
            item.PqrsId = pqrs.PqrsId;
            item.FilingNumber = pqrs.FilingNumber;
            item.Type = pqrs.Type;
            item.Status = pqrs.Status;
            item.Subject = pqrs.Subject;
            item.CreatedAt = pqrs.CreatedAt;
            item.DueDate = DateOnly.FromDateTime(pqrs.DueDate);
            item.IsOverdue = open && today > pqrs.DueDate.Date;
            item.BusinessDaysRemaining = open ? ColombianCalendar.BusinessDaysBetween(today, pqrs.DueDate.Date) : null;
            item.AssignedToId = pqrs.AssignedToId;
            item.RespondedAt = pqrs.RespondedAt;
        }
    }
}
