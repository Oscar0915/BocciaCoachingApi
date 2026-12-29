using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.BackOffice;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BocciaCoaching.Services.BackOffice
{
    public interface ITicketService
    {
        // Solicitante
        Task<ResponseContract<TicketDetailDto>> CreateAsync(Guid requesterId, CreateTicketDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<PagedResult<TicketListItemDto>>> GetMineAsync(Guid requesterId, MyTicketsQuery query, CancellationToken cancellationToken = default);
        Task<ResponseContract<TicketDetailDto>> GetMineByIdAsync(Guid requesterId, Guid ticketId, CancellationToken cancellationToken = default);
        Task<ResponseContract<TicketDetailDto>> AddRequesterMessageAsync(Guid requesterId, Guid ticketId, TicketMessageDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<TicketDetailDto>> CloseMineAsync(Guid requesterId, Guid ticketId, CancellationToken cancellationToken = default);
        Task<ResponseContract<TicketDetailDto>> ReopenMineAsync(Guid requesterId, Guid ticketId, TicketMessageDto dto, CancellationToken cancellationToken = default);

        // Back office
        Task<ResponseContract<PagedResult<TicketListItemDto>>> SearchAsync(TicketQuery query, CancellationToken cancellationToken = default);
        Task<ResponseContract<TicketDetailDto>> GetAsync(Guid ticketId, CancellationToken cancellationToken = default);
        Task<ResponseContract<TicketDetailDto>> AssignAsync(Guid actorId, Guid ticketId, AssignCaseDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<TicketDetailDto>> ChangeStatusAsync(Guid actorId, Guid ticketId, TicketChangeStatusDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<TicketDetailDto>> ChangePriorityAsync(Guid actorId, Guid ticketId, TicketChangePriorityDto dto, CancellationToken cancellationToken = default);
        Task<ResponseContract<TicketDetailDto>> ReplyAsync(Guid actorId, Guid ticketId, TicketStaffReplyDto dto, CancellationToken cancellationToken = default);

        // Adjuntos (requesterId null = equipo de soporte, ve también los de notas internas)
        Task<TicketAttachmentFile?> GetAttachmentAsync(Guid? requesterId, Guid ticketId, Guid attachmentId, CancellationToken cancellationToken = default);
    }

    /// <summary>Contenido de una imagen adjunta lista para descargar.</summary>
    public sealed record TicketAttachmentFile(string FileName, string ContentType, byte[] Content);

    /// <summary>
    /// ES: Tickets de soporte técnico.
    /// - Número consecutivo anual: TCK-2026-000001.
    /// - SLA por prioridad (horas configurables): <c>DueAt = CreatedAt + horas</c>; al cambiar la prioridad se recalcula.
    /// - La primera respuesta pública del equipo registra <c>FirstResponseAt</c> (métrica de tiempo de primera respuesta).
    /// - Si el usuario responde mientras el ticket espera por él, vuelve a EnProgreso.
    /// - Los cambios de estado, prioridad y asignación quedan como mensajes de sistema.
    /// </summary>
    public sealed class TicketService(
        ApplicationDbContext context,
        ICaseSequenceRepository sequences,
        BackOfficeNotifier notifier,
        BackOfficeClock clock,
        IOptions<BackOfficeOptions> options,
        ILogger<TicketService> logger,
        ImageStore? imageStore = null) : ITicketService
    {
        private const string NotFoundMessage = "El ticket no existe.";
        private const string ClosedMessage = "El ticket está cerrado.";

        private static bool IsOpen(TicketStatus status)
            => status is TicketStatus.Abierto or TicketStatus.EnProgreso or TicketStatus.EsperandoUsuario;

        // ======================= Solicitante =======================

        public async Task<ResponseContract<TicketDetailDto>> CreateAsync(Guid requesterId, CreateTicketDto dto, CancellationToken cancellationToken = default)
        {
            var requester = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == requesterId, cancellationToken);
            if (requester is null)
                return ResponseContract<TicketDetailDto>.Unauthorized("Usuario no válido.");

            if (!TicketAttachmentParser.TryParse(dto.Attachments, out var images, out var attachmentError))
                return ResponseContract<TicketDetailDto>.Invalid(attachmentError!);

            var priority = dto.Priority ?? TicketPriority.Media;
            if (priority == TicketPriority.Urgente)
                priority = TicketPriority.Alta; // "Urgente" la decide el equipo de soporte

            var now = clock.UtcNow;
            var ticket = new SupportTicket
            {
                TicketId = Guid.NewGuid(),
                TicketNumber = await sequences.NextNumberAsync("TCK", clock.LocalToday.Year, cancellationToken),
                Subject = dto.Subject.Trim(),
                Description = dto.Description.Trim(),
                Category = dto.Category!.Value,
                Priority = priority,
                Status = TicketStatus.Abierto,
                RequesterId = requesterId,
                DueAt = now.AddHours(options.Value.SlaHoursFor(priority)),
                CreatedAt = now
            };

            context.SupportTickets.Add(ticket);
            await AddAttachmentsAsync(ticket.TicketId, null, requesterId, images, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Ticket {TicketNumber} creado por {UserId}", ticket.TicketNumber, requesterId);

            await notifier.TicketCreatedAsync(ticket, requester.Email, requester.FirstName);
            await notifier.TicketTeamAlertAsync(ticket);

            return ResponseContract<TicketDetailDto>.Created((await LoadDetailAsync(ticket.TicketId, false, cancellationToken))!,
                $"Ticket {ticket.TicketNumber} creado");
        }

        public async Task<ResponseContract<PagedResult<TicketListItemDto>>> GetMineAsync(Guid requesterId, MyTicketsQuery query, CancellationToken cancellationToken = default)
        {
            var source = context.SupportTickets.AsNoTracking().Where(t => t.RequesterId == requesterId);
            if (query.Status is { } status)
                source = source.Where(t => t.Status == status);
            return ResponseContract<PagedResult<TicketListItemDto>>.Ok(await PageAsync(source, query, false, cancellationToken));
        }

        public async Task<ResponseContract<TicketDetailDto>> GetMineByIdAsync(Guid requesterId, Guid ticketId, CancellationToken cancellationToken = default)
        {
            var detail = await LoadDetailAsync(ticketId, false, cancellationToken);
            return detail is null || detail.RequesterId != requesterId
                ? ResponseContract<TicketDetailDto>.NotFound(NotFoundMessage)
                : ResponseContract<TicketDetailDto>.Ok(detail);
        }

        public async Task<ResponseContract<TicketDetailDto>> AddRequesterMessageAsync(Guid requesterId, Guid ticketId, TicketMessageDto dto, CancellationToken cancellationToken = default)
        {
            var ticket = await context.SupportTickets.FirstOrDefaultAsync(t => t.TicketId == ticketId && t.RequesterId == requesterId, cancellationToken);
            if (ticket is null)
                return ResponseContract<TicketDetailDto>.NotFound(NotFoundMessage);
            if (ticket.Status == TicketStatus.Cerrado)
                return ResponseContract<TicketDetailDto>.Conflict(ClosedMessage + " Crea uno nuevo si necesitas más ayuda.");
            if (!TicketAttachmentParser.TryParse(dto.Attachments, out var images, out var attachmentError))
                return ResponseContract<TicketDetailDto>.Invalid(attachmentError!);

            var message = AddMessage(ticket, requesterId, dto.Message.Trim());
            await AddAttachmentsAsync(ticket.TicketId, message.TicketMessageId, requesterId, images, cancellationToken);
            if (ticket.Status is TicketStatus.EsperandoUsuario or TicketStatus.Resuelto)
                SetStatus(ticket, TicketStatus.EnProgreso, requesterId);

            await context.SaveChangesAsync(cancellationToken);
            return await DetailResultAsync(ticketId, false, "Mensaje enviado", cancellationToken);
        }

        public async Task<ResponseContract<TicketDetailDto>> CloseMineAsync(Guid requesterId, Guid ticketId, CancellationToken cancellationToken = default)
        {
            var ticket = await context.SupportTickets.FirstOrDefaultAsync(t => t.TicketId == ticketId && t.RequesterId == requesterId, cancellationToken);
            if (ticket is null)
                return ResponseContract<TicketDetailDto>.NotFound(NotFoundMessage);
            if (ticket.Status == TicketStatus.Cerrado)
                return ResponseContract<TicketDetailDto>.Conflict(ClosedMessage);

            SetStatus(ticket, TicketStatus.Cerrado, requesterId, "Cerrado por el usuario");
            await context.SaveChangesAsync(cancellationToken);
            return await DetailResultAsync(ticketId, false, "Ticket cerrado", cancellationToken);
        }

        public async Task<ResponseContract<TicketDetailDto>> ReopenMineAsync(Guid requesterId, Guid ticketId, TicketMessageDto dto, CancellationToken cancellationToken = default)
        {
            var ticket = await context.SupportTickets.FirstOrDefaultAsync(t => t.TicketId == ticketId && t.RequesterId == requesterId, cancellationToken);
            if (ticket is null)
                return ResponseContract<TicketDetailDto>.NotFound(NotFoundMessage);
            if (ticket.Status != TicketStatus.Resuelto)
                return ResponseContract<TicketDetailDto>.Conflict("Solo puedes reabrir un ticket resuelto.");
            if (!TicketAttachmentParser.TryParse(dto.Attachments, out var images, out var attachmentError))
                return ResponseContract<TicketDetailDto>.Invalid(attachmentError!);

            var message = AddMessage(ticket, requesterId, dto.Message.Trim());
            await AddAttachmentsAsync(ticket.TicketId, message.TicketMessageId, requesterId, images, cancellationToken);
            SetStatus(ticket, ticket.AssignedToId is null ? TicketStatus.Abierto : TicketStatus.EnProgreso, requesterId, "Reabierto por el usuario");
            await context.SaveChangesAsync(cancellationToken);
            await notifier.TicketTeamAlertAsync(ticket);
            return await DetailResultAsync(ticketId, false, "Ticket reabierto", cancellationToken);
        }

        // ======================= Back office =======================

        public async Task<ResponseContract<PagedResult<TicketListItemDto>>> SearchAsync(TicketQuery query, CancellationToken cancellationToken = default)
        {
            var now = clock.UtcNow;
            var source = context.SupportTickets.AsNoTracking().AsQueryable();

            if (query.Status is { } status) source = source.Where(t => t.Status == status);
            if (query.Priority is { } priority) source = source.Where(t => t.Priority == priority);
            if (query.Category is { } category) source = source.Where(t => t.Category == category);
            if (query.AssignedToId is { } assignee) source = source.Where(t => t.AssignedToId == assignee);
            if (query.Unassigned == true) source = source.Where(t => t.AssignedToId == null);
            if (query.OpenOnly == true || query.Overdue == true)
                source = source.Where(t => t.Status == TicketStatus.Abierto || t.Status == TicketStatus.EnProgreso || t.Status == TicketStatus.EsperandoUsuario);
            if (query.Overdue == true) source = source.Where(t => t.DueAt < now);

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim();
                source = source.Where(t => t.TicketNumber.Contains(term) || t.Subject.Contains(term)
                                           || t.Requester!.FirstName!.Contains(term) || t.Requester!.LastName!.Contains(term)
                                           || t.Requester!.Email!.Contains(term));
            }

            return ResponseContract<PagedResult<TicketListItemDto>>.Ok(await PageAsync(source, query, true, cancellationToken));
        }

        public Task<ResponseContract<TicketDetailDto>> GetAsync(Guid ticketId, CancellationToken cancellationToken = default)
            => DetailResultAsync(ticketId, true, "Operación exitosa", cancellationToken);

        public async Task<ResponseContract<TicketDetailDto>> AssignAsync(Guid actorId, Guid ticketId, AssignCaseDto dto, CancellationToken cancellationToken = default)
        {
            var ticket = await context.SupportTickets.FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken);
            if (ticket is null)
                return ResponseContract<TicketDetailDto>.NotFound(NotFoundMessage);
            if (ticket.Status == TicketStatus.Cerrado)
                return ResponseContract<TicketDetailDto>.Conflict(ClosedMessage);

            string text = "Ticket sin asignar";
            if (dto.AssignedToId is { } assigneeId)
            {
                if (!await context.IsActiveStaffAsync(assigneeId, cancellationToken))
                    return ResponseContract<TicketDetailDto>.Invalid("Solo se puede asignar a usuarios activos con rol Admin o Support.");
                var assignee = await context.Users.AsNoTracking().FirstAsync(u => u.UserId == assigneeId, cancellationToken);
                text = $"Asignado a {StaffQueries.FullName(assignee)}";
            }

            ticket.AssignedToId = dto.AssignedToId;
            AddMessage(ticket, actorId, text, isInternal: true, isSystem: true);
            await context.SaveChangesAsync(cancellationToken);
            return await DetailResultAsync(ticketId, true, "Asignación actualizada", cancellationToken);
        }

        public async Task<ResponseContract<TicketDetailDto>> ChangeStatusAsync(Guid actorId, Guid ticketId, TicketChangeStatusDto dto, CancellationToken cancellationToken = default)
        {
            var ticket = await context.SupportTickets.Include(t => t.Requester).FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken);
            if (ticket is null)
                return ResponseContract<TicketDetailDto>.NotFound(NotFoundMessage);

            var target = dto.Status!.Value;
            if (target == ticket.Status)
                return ResponseContract<TicketDetailDto>.Conflict($"El ticket ya está en estado {target}.");

            if (!string.IsNullOrWhiteSpace(dto.Message))
                RegisterStaffPublicMessage(ticket, actorId, dto.Message.Trim());
            SetStatus(ticket, target, actorId);

            await context.SaveChangesAsync(cancellationToken);
            await notifier.TicketStatusChangedAsync(ticket, ticket.Requester?.Email, ticket.Requester?.FirstName);
            return await DetailResultAsync(ticketId, true, "Estado actualizado", cancellationToken);
        }

        public async Task<ResponseContract<TicketDetailDto>> ChangePriorityAsync(Guid actorId, Guid ticketId, TicketChangePriorityDto dto, CancellationToken cancellationToken = default)
        {
            var ticket = await context.SupportTickets.FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken);
            if (ticket is null)
                return ResponseContract<TicketDetailDto>.NotFound(NotFoundMessage);

            var priority = dto.Priority!.Value;
            if (priority == ticket.Priority)
                return await DetailResultAsync(ticketId, true, "Sin cambios", cancellationToken);

            AddMessage(ticket, actorId, $"Prioridad: {ticket.Priority} → {priority}", isInternal: false, isSystem: true);
            ticket.Priority = priority;
            ticket.DueAt = ticket.CreatedAt.AddHours(options.Value.SlaHoursFor(priority));
            await context.SaveChangesAsync(cancellationToken);
            return await DetailResultAsync(ticketId, true, "Prioridad actualizada; SLA recalculado", cancellationToken);
        }

        public async Task<ResponseContract<TicketDetailDto>> ReplyAsync(Guid actorId, Guid ticketId, TicketStaffReplyDto dto, CancellationToken cancellationToken = default)
        {
            var ticket = await context.SupportTickets.Include(t => t.Requester).FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken);
            if (ticket is null)
                return ResponseContract<TicketDetailDto>.NotFound(NotFoundMessage);
            if (ticket.Status == TicketStatus.Cerrado && !dto.IsInternal)
                return ResponseContract<TicketDetailDto>.Conflict(ClosedMessage);
            if (!TicketAttachmentParser.TryParse(dto.Attachments, out var images, out var attachmentError))
                return ResponseContract<TicketDetailDto>.Invalid(attachmentError!);

            var message = dto.Message.Trim();
            var statusChanged = false;

            if (dto.IsInternal)
            {
                var note = AddMessage(ticket, actorId, message, isInternal: true);
                await AddAttachmentsAsync(ticket.TicketId, note.TicketMessageId, actorId, images, cancellationToken);
            }
            else
            {
                var reply = RegisterStaffPublicMessage(ticket, actorId, message);
                await AddAttachmentsAsync(ticket.TicketId, reply.TicketMessageId, actorId, images, cancellationToken);
                var target = dto.Status ?? (ticket.Status == TicketStatus.Abierto ? TicketStatus.EnProgreso : ticket.Status);
                if (target != ticket.Status)
                {
                    SetStatus(ticket, target, actorId);
                    statusChanged = dto.Status is not null;
                }
            }

            if (dto.IsInternal && dto.Status is { } internalTarget && internalTarget != ticket.Status)
            {
                SetStatus(ticket, internalTarget, actorId);
                statusChanged = true;
            }

            await context.SaveChangesAsync(cancellationToken);

            if (!dto.IsInternal)
                await notifier.TicketRepliedAsync(ticket, message, ticket.Requester?.Email, ticket.Requester?.FirstName);
            else if (statusChanged)
                await notifier.TicketStatusChangedAsync(ticket, ticket.Requester?.Email, ticket.Requester?.FirstName);

            return await DetailResultAsync(ticketId, true, dto.IsInternal ? "Nota interna agregada" : "Respuesta enviada al usuario", cancellationToken);
        }

        // ======================= helpers =======================

        private TicketMessage RegisterStaffPublicMessage(SupportTicket ticket, Guid actorId, string message)
        {
            var created = AddMessage(ticket, actorId, message);
            ticket.FirstResponseAt ??= clock.UtcNow;
            ticket.AssignedToId ??= actorId;
            return created;
        }

        private void SetStatus(SupportTicket ticket, TicketStatus target, Guid actorId, string? note = null)
        {
            var now = clock.UtcNow;
            AddMessage(ticket, actorId, note ?? $"Estado: {BackOfficeNotifier.TicketStatusLabel(ticket.Status)} → {BackOfficeNotifier.TicketStatusLabel(target)}",
                isInternal: false, isSystem: true);

            ticket.Status = target;
            ticket.UpdatedAt = now;
            ticket.ResolvedAt = target switch
            {
                TicketStatus.Resuelto => now,
                TicketStatus.Cerrado => ticket.ResolvedAt ?? now,
                _ => null
            };
            ticket.ClosedAt = target == TicketStatus.Cerrado ? now : null;
        }

        private TicketMessage AddMessage(SupportTicket ticket, Guid authorId, string body, bool isInternal = false, bool isSystem = false)
        {
            var now = clock.UtcNow;
            var message = new TicketMessage
            {
                TicketMessageId = Guid.NewGuid(), TicketId = ticket.TicketId, AuthorId = authorId,
                Body = body, IsInternal = isInternal, IsSystem = isSystem, CreatedAt = now
            };
            context.TicketMessages.Add(message);
            ticket.UpdatedAt = now;
            return message;
        }

        private async Task AddAttachmentsAsync(
            Guid ticketId, Guid? messageId, Guid uploaderId, IReadOnlyList<ParsedTicketImage> images, CancellationToken ct)
        {
            var now = clock.UtcNow;
            foreach (var image in images)
            {
                var key = imageStore is null
                    ? null
                    : await imageStore.TryPutAsync(Convert.FromBase64String(image.Base64), image.ContentType, ImageStore.Tickets, ct);
                context.TicketAttachments.Add(new TicketAttachment
                {
                    AttachmentId = Guid.NewGuid(),
                    TicketId = ticketId,
                    TicketMessageId = messageId,
                    FileName = image.FileName,
                    ContentType = image.ContentType,
                    SizeBytes = image.SizeBytes,
                    DataBase64 = key is null ? image.Base64 : string.Empty,
                    StorageKey = key,
                    UploadedById = uploaderId,
                    CreatedAt = now
                });
            }
        }

        public async Task<TicketAttachmentFile?> GetAttachmentAsync(Guid? requesterId, Guid ticketId, Guid attachmentId, CancellationToken cancellationToken = default)
        {
            if (requesterId is { } owner &&
                !await context.SupportTickets.AnyAsync(t => t.TicketId == ticketId && t.RequesterId == owner, cancellationToken))
                return null;

            var row = await context.TicketAttachments.AsNoTracking()
                .Where(a => a.AttachmentId == attachmentId && a.TicketId == ticketId)
                .Select(a => new { a.FileName, a.ContentType, a.DataBase64, a.StorageKey, a.TicketMessageId })
                .FirstOrDefaultAsync(cancellationToken);
            if (row is null)
                return null;

            // El solicitante no puede ver adjuntos de notas internas.
            if (requesterId is not null && row.TicketMessageId is { } messageId &&
                await context.TicketMessages.AnyAsync(m => m.TicketMessageId == messageId && m.IsInternal, cancellationToken))
                return null;

            try
            {
                var base64 = await ImageStore.Base64Async(imageStore, row.StorageKey, row.DataBase64, cancellationToken);
                return base64 is null ? null : new TicketAttachmentFile(row.FileName, row.ContentType, Convert.FromBase64String(base64));
            }
            catch (FormatException)
            {
                logger.LogWarning("Adjunto {AttachmentId} con base64 inválido", attachmentId);
                return null;
            }
        }

        private async Task<List<TicketAttachmentDto>> LoadAttachmentsAsync(Guid ticketId, Guid requesterId, HashSet<Guid> visibleMessageIds, bool forStaff, CancellationToken cancellationToken)
        {
            try
            {
                var rows = await context.TicketAttachments.AsNoTracking()
                    .Where(a => a.TicketId == ticketId)
                    .OrderBy(a => a.CreatedAt)
                    .Select(a => new TicketAttachmentDto
                    {
                        AttachmentId = a.AttachmentId,
                        TicketMessageId = a.TicketMessageId,
                        FileName = a.FileName,
                        ContentType = a.ContentType,
                        SizeBytes = a.SizeBytes,
                        FromRequester = a.UploadedById == requesterId,
                        CreatedAt = a.CreatedAt
                    })
                    .ToListAsync(cancellationToken);

                return forStaff
                    ? rows
                    : rows.Where(a => a.TicketMessageId is null || visibleMessageIds.Contains(a.TicketMessageId.Value)).ToList();
            }
            catch (Exception ex) when (IsMissingTable(ex))
            {
                logger.LogWarning("La tabla TicketAttachment no existe todavía; el ticket se muestra sin adjuntos.");
                return new List<TicketAttachmentDto>();
            }
        }

        private static bool IsMissingTable(Exception ex)
        {
            for (var e = ex; e is not null; e = e.InnerException)
                if (e is MySqlConnector.MySqlException { Number: 1146 })
                    return true;
            return false;
        }

        private async Task<ResponseContract<TicketDetailDto>> DetailResultAsync(Guid ticketId, bool forStaff, string message, CancellationToken cancellationToken)
        {
            var detail = await LoadDetailAsync(ticketId, forStaff, cancellationToken);
            return detail is null
                ? ResponseContract<TicketDetailDto>.NotFound(NotFoundMessage)
                : ResponseContract<TicketDetailDto>.Ok(detail, message);
        }

        private async Task<PagedResult<TicketListItemDto>> PageAsync(IQueryable<SupportTicket> source, PageQuery query, bool forStaff, CancellationToken cancellationToken)
        {
            var total = await source.CountAsync(cancellationToken);
            var rows = await source
                .OrderByDescending(t => t.CreatedAt)
                .Skip(query.Skip).Take(query.PageSize)
                .Select(t => new
                {
                    Ticket = t,
                    RequesterFirst = t.Requester!.FirstName, RequesterLast = t.Requester!.LastName,
                    AssigneeFirst = t.AssignedTo!.FirstName, AssigneeLast = t.AssignedTo!.LastName
                })
                .ToListAsync(cancellationToken);

            var now = clock.UtcNow;
            return new PagedResult<TicketListItemDto>
            {
                Page = query.Page,
                PageSize = query.PageSize,
                TotalItems = total,
                Items = rows.Select(r =>
                {
                    var item = new TicketListItemDto();
                    Fill(item, r.Ticket, now);
                    item.RequesterName = $"{r.RequesterFirst} {r.RequesterLast}".Trim();
                    if (forStaff && r.Ticket.AssignedToId is not null)
                        item.AssignedToName = $"{r.AssigneeFirst} {r.AssigneeLast}".Trim();
                    if (!forStaff)
                        item.AssignedToId = null;
                    return item;
                }).ToList()
            };
        }

        private async Task<TicketDetailDto?> LoadDetailAsync(Guid ticketId, bool forStaff, CancellationToken cancellationToken)
        {
            var ticket = await context.SupportTickets.AsNoTracking()
                .Include(t => t.Requester)
                .Include(t => t.AssignedTo)
                .FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken);
            if (ticket is null)
                return null;

            var messages = await context.TicketMessages.AsNoTracking()
                .Where(m => m.TicketId == ticketId && (forStaff || !m.IsInternal))
                .OrderBy(m => m.CreatedAt)
                .Select(m => new { Message = m, m.Author!.FirstName, m.Author!.LastName })
                .ToListAsync(cancellationToken);

            var detail = new TicketDetailDto
            {
                Description = ticket.Description,
                RequesterId = ticket.RequesterId,
                RequesterName = StaffQueries.FullName(ticket.Requester),
                RequesterEmail = forStaff ? ticket.Requester?.Email : null,
                ResolvedAt = ticket.ResolvedAt,
                ClosedAt = ticket.ClosedAt,
                AssignedToName = forStaff ? StaffQueries.FullName(ticket.AssignedTo) : null,
                Messages = messages.Select(x =>
                {
                    var fromRequester = x.Message.AuthorId == ticket.RequesterId;
                    return new TicketMessageItemDto
                    {
                        TicketMessageId = x.Message.TicketMessageId,
                        Body = x.Message.Body,
                        IsInternal = x.Message.IsInternal,
                        IsSystem = x.Message.IsSystem,
                        IsFromRequester = fromRequester,
                        AuthorName = fromRequester || forStaff ? $"{x.FirstName} {x.LastName}".Trim() : "Equipo de soporte",
                        CreatedAt = x.Message.CreatedAt
                    };
                }).ToList()
            };

            detail.Attachments = await LoadAttachmentsAsync(ticketId, ticket.RequesterId,
                detail.Messages.Select(m => m.TicketMessageId).ToHashSet(), forStaff, cancellationToken);
            var byMessage = detail.Attachments
                .Where(a => a.TicketMessageId is not null)
                .GroupBy(a => a.TicketMessageId!.Value)
                .ToDictionary(g => g.Key, g => g.Select(a => a.AttachmentId).ToList());
            foreach (var item in detail.Messages)
                if (byMessage.TryGetValue(item.TicketMessageId, out var ids))
                    item.AttachmentIds = ids;

            Fill(detail, ticket, clock.UtcNow);
            if (!forStaff)
                detail.AssignedToId = null;
            return detail;
        }

        private static void Fill(TicketListItemDto item, SupportTicket ticket, DateTime now)
        {
            item.TicketId = ticket.TicketId;
            item.TicketNumber = ticket.TicketNumber;
            item.Subject = ticket.Subject;
            item.Category = ticket.Category;
            item.Priority = ticket.Priority;
            item.Status = ticket.Status;
            item.CreatedAt = ticket.CreatedAt;
            item.UpdatedAt = ticket.UpdatedAt;
            item.DueAt = DateTime.SpecifyKind(ticket.DueAt, DateTimeKind.Utc);
            item.IsOverdue = IsOpen(ticket.Status) && now > ticket.DueAt;
            item.FirstResponseAt = ticket.FirstResponseAt;
            item.AssignedToId = ticket.AssignedToId;
        }
    }
}
