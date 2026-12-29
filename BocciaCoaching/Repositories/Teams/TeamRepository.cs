using BocciaCoaching.Infrastructure.Auth;
﻿using System.Linq.Expressions;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Team;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Interfaces.ITeams;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Repositories.Teams
{
    public class TeamRepository(ApplicationDbContext context, BocciaCoaching.Services.ImageStore? imageStore = null) : ITeamRepository
    {
        /// <summary>
        /// ES: Proyección a <see cref="TeamSummaryDto"/> traducida a SQL (el conteo de integrantes
        /// se resuelve con una subconsulta, sin cargar entidades en memoria).
        /// </summary>
        private Expression<Func<Team, TeamSummaryDto>> ToSummary => t => new TeamSummaryDto
        {
            TeamId = t.TeamId,
            NameTeam = t.NameTeam,
            Description = t.Description,
            CoachId = t.CoachId,
            Status = t.Status,
            Image = t.Image,
            Bc1 = t.Bc1,
            Bc2 = t.Bc2,
            Bc3 = t.Bc3,
            Bc4 = t.Bc4,
            Level = t.Level ?? "club",
            Pairs = t.Pairs,
            Teams = t.Teams,
            Country = t.Country,
            Region = t.Region,
            CountryCode = t.CountryCode,
            SubdivisionCode = t.SubdivisionCode,
            MunicipalityCode = t.MunicipalityCode,
            City = t.City,
            CreatedAt = t.CreatedAt,
            UpdatedAt = t.UpdatedAt,
            MemberCount = context.TeamsUsers.Count(tu => tu.TeamId == t.TeamId && tu.Status),
            OrganizationId = t.OrganizationId,
            OrganizationName = context.Organizations.Where(o => o.OrganizationId == t.OrganizationId).Select(o => o.Name).FirstOrDefault()
        };

        public async Task<Guid> AddTeamAsync(RequestTeamDto requestTeamDto, CancellationToken cancellationToken = default)
        {
            var team = new Team
            {
                CoachId = requestTeamDto.CoachId,
                NameTeam = requestTeamDto.NameTeam,
                Description = requestTeamDto.Description,
                Image = requestTeamDto.Image,
                Bc1 = requestTeamDto.Bc1,
                Bc2 = requestTeamDto.Bc2,
                Bc3 = requestTeamDto.Bc3,
                Bc4 = requestTeamDto.Bc4,
                Level = BocciaCoaching.Models.Entities.TeamLevels.Normalize(requestTeamDto.Level),
                Pairs = requestTeamDto.Pairs,
                Teams = requestTeamDto.Teams,
                Country = requestTeamDto.Country,
                Region = requestTeamDto.Region,
                CountryCode = requestTeamDto.CountryCode,
                SubdivisionCode = requestTeamDto.SubdivisionCode,
                MunicipalityCode = requestTeamDto.MunicipalityCode,
                City = requestTeamDto.City,
                CreatedAt = DateTime.UtcNow
            };

            // El entrenador queda vinculado al equipo. Un único SaveChanges = una sola transacción:
            // antes eran dos escrituras y un fallo en la segunda dejaba el equipo sin entrenador.
            context.Teams.Add(team);
            context.TeamsUsers.Add(new TeamUser
            {
                Team = team,
                UserId = requestTeamDto.CoachId,
                DateCreation = DateTime.Now
            });

            await context.SaveChangesAsync(cancellationToken);
            return team.TeamId;
        }

        public Task<TeamSummaryDto?> GetTeamByIdAsync(Guid teamId, CancellationToken cancellationToken = default)
        {
            return context.Teams
                .AsNoTracking()
                .Where(t => t.TeamId == teamId)
                .Select(ToSummary)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public Task<List<TeamSummaryDto>> GetTeamsForUserAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            // Una sola consulta (antes: una para los IDs vía TeamUser + otra con Contains).
            return context.Teams
                .AsNoTracking()
                .Where(t => (t.Status == null || t.Status == true) &&
                            (t.CoachId == userId ||
                             context.TeamsUsers.Any(tu => tu.TeamId == t.TeamId && tu.UserId == userId && tu.Status)))
                .Select(ToSummary)
                .ToListAsync(cancellationToken);
        }

        public Task<List<TeamMemberDto>> GetTeamMembersAsync(Guid teamId, Guid? roleId, CancellationToken cancellationToken = default)
        {
            // Filtro por rol y proyección en SQL (antes se cargaban todos los usuarios con sus roles
            // en memoria y se filtraba después).
            var query = context.TeamsUsers
                .AsNoTracking()
                .Where(tu => tu.TeamId == teamId && tu.User != null);

            if (roleId.HasValue)
            {
                var role = roleId.Value;
                query = query.Where(tu => tu.User!.UserRoles!.Any(ur => ur.RolId == role));
            }

            return query
                .Select(tu => new TeamMemberDto
                {
                    UserId = tu.User!.UserId,
                    Dni = tu.User.Dni,
                    FirstName = tu.User.FirstName,
                    LastName = tu.User.LastName,
                    Email = tu.User.Email,
                    Address = tu.User.Address,
                    Country = tu.User.Country,
                    CountryCode = tu.User.CountryCode,
                    SubdivisionCode = tu.User.SubdivisionCode,
                    MunicipalityCode = tu.User.MunicipalityCode,
                    City = tu.User.City,
                    Image = tu.User.Image,
                    Category = tu.User.Category,
                    Seniority = tu.User.Seniority,
                    BirthDate = tu.User.BirthDate,
                    Gender = tu.User.Gender,
                    DominantHand = tu.User.DominantHand,
                    HeightCm = tu.User.HeightCm,
                    WeightKg = tu.User.WeightKg,
                    ShirtSize = tu.User.ShirtSize,
                    JacketSize = tu.User.JacketSize,
                    PantsSize = tu.User.PantsSize,
                    ShoeSize = tu.User.ShoeSize,
                    SizeNotes = tu.User.SizeNotes,
                    Club = tu.User.Club,
                    VerifiedAt = tu.User.VerifiedAt,
                    VerifiedSummary = tu.User.VerifiedSummary,
                    Status = tu.User.Status,
                    CreatedAt = tu.User.CreatedAt,
                    UpdatedAt = tu.User.UpdatedAt
                })
                .ToListAsync(cancellationToken);
        }

        public async Task AddTeamMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken = default)
        {
            await AddOrReactivateAsync(teamId, userId, cancellationToken);
            // Si venía de otro equipo con un macro vigente y este es su único equipo, el macro pasa aquí.
            await BocciaCoaching.Services.Planning.ActiveMacroTransfer.TryAsync(context, userId, cancellationToken);
        }

        private async Task AddOrReactivateAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
        {
            // Si había salido del equipo (Status = false) se reactiva en vez de duplicar la fila.
            var previous = await context.TeamsUsers.IgnoreQueryFilters()
                .FirstOrDefaultAsync(tu => tu.TeamId == teamId && tu.UserId == userId, cancellationToken);
            if (previous is not null)
            {
                previous.Status = true;
                previous.DateCreation = DateTime.Now;
                await context.SaveChangesAsync(cancellationToken);
                return;
            }

            context.TeamsUsers.Add(new TeamUser
            {
                TeamId = teamId,
                UserId = userId,
                DateCreation = DateTime.Now
            });

            await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<bool> UpdateTeamAsync(RequestUpdateTeamDto dto, CancellationToken cancellationToken = default)
        {
            var team = await context.Teams.FirstOrDefaultAsync(t => t.TeamId == dto.TeamId, cancellationToken);
            if (team is null)
                return false;

            var previousImage = team.Image;
            if (dto.RemoveImage == true)
                team.Image = null;
            else if (!string.IsNullOrWhiteSpace(dto.Image))
                team.Image = dto.Image;

            if (!string.IsNullOrWhiteSpace(dto.NameTeam))
                team.NameTeam = dto.NameTeam.Trim();
            if (dto.Description != null)
                team.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
            if (dto.Pairs.HasValue) team.Pairs = dto.Pairs;
            if (dto.Teams.HasValue) team.Teams = dto.Teams;

            team.Bc1 = dto.Bc1;
            team.Bc2 = dto.Bc2;
            team.Bc3 = dto.Bc3;
            team.Bc4 = dto.Bc4;
            if (dto.Level != null) team.Level = BocciaCoaching.Models.Entities.TeamLevels.Normalize(dto.Level);
            team.Country = dto.Country;
            team.Region = dto.Region;
            team.CountryCode = dto.CountryCode;
            team.SubdivisionCode = dto.SubdivisionCode;
            team.MunicipalityCode = dto.MunicipalityCode;
            team.City = dto.City;
            team.UpdatedAt = DateTime.UtcNow;

            // La entidad ya está rastreada: EF solo actualiza las columnas que cambiaron
            // (context.Teams.Update marcaba todas las columnas como modificadas).
            await context.SaveChangesAsync(cancellationToken);
            if (imageStore != null && previousImage != team.Image) await imageStore.DeleteAsync(previousImage);
            return true;
        }

        public Task<bool> TeamExistsAsync(Guid teamId, CancellationToken cancellationToken = default)
            => context.Teams.AnyAsync(t => t.TeamId == teamId, cancellationToken);

        public Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken = default)
            => context.Users.AnyAsync(u => u.UserId == userId, cancellationToken);

        public Task<string?> TeamOrganizationNameAsync(Guid teamId, CancellationToken cancellationToken = default)
            => OrgAccess.TeamOrganizationNameAsync(context, teamId, cancellationToken);

        public Task<bool> IsUserInTeam(Guid userId, Guid teamId, CancellationToken cancellationToken = default)
            => context.TeamsUsers.AnyAsync(tu => tu.UserId == userId && tu.TeamId == teamId && tu.Status, cancellationToken);

        public Task<int> CountTeamsByUserIdAsync(Guid userId)
            => context.Teams.CountAsync(t => t.CoachId == userId && (t.Status == null || t.Status == true));

        public Task<int> CountAthletesByTeamIdAsync(Guid teamId)
            => context.TeamsUsers.CountAsync(tu => tu.TeamId == teamId);
    }
}
