using BocciaCoaching.Infrastructure.Auth;
﻿using System.Buffers.Text;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Models.DTO.Team;
using BocciaCoaching.Repositories.Interfaces.ITeams;
using BocciaCoaching.Repositories.Statistic.Interfce;
using BocciaCoaching.Services.Interfaces;

namespace BocciaCoaching.Services
{
    /// <summary>
    /// ES: Reglas de negocio de equipos. Los errores esperados se devuelven como
    /// <see cref="ResponseContract{T}"/> con su <see cref="ResultStatus"/>; los inesperados se
    /// propagan y los maneja <c>GlobalExceptionHandler</c> (log + respuesta estándar).
    /// </summary>
    public class TeamService(
        ITeamRepository teamRepository, IStatisticAssessStrength statisticAssessStrength, ImageStore? imageStore = null) : ITeamService
    {
        public async Task<ResponseContract<Guid>> CreateTeamAsync(RequestTeamDto requestTeamDto, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(requestTeamDto.NameTeam))
                return ResponseContract<Guid>.Invalid("El nombre del equipo es obligatorio.");
            requestTeamDto.NameTeam = requestTeamDto.NameTeam.Trim();
            if (requestTeamDto.NameTeam.Length is < 3 or > 100)
                return ResponseContract<Guid>.Invalid("El nombre del equipo debe tener entre 3 y 100 caracteres.");
            if (requestTeamDto.Description is { Length: > 500 })
                return ResponseContract<Guid>.Invalid("La descripción no puede superar 500 caracteres.");

            var (image, imageError) = NormalizeImage(requestTeamDto.Image);
            if (imageError != null) return ResponseContract<Guid>.Invalid(imageError);
            requestTeamDto.Image = image;

            if (!await teamRepository.UserExistsAsync(requestTeamDto.CoachId, cancellationToken))
                return ResponseContract<Guid>.NotFound("El entrenador indicado no existe.");

            if (NormalizeLocation(requestTeamDto) is { } geoError)
                return ResponseContract<Guid>.Invalid(geoError);

            requestTeamDto.Image = await StoreImageAsync(requestTeamDto.Image, cancellationToken);
            var teamId = await teamRepository.AddTeamAsync(requestTeamDto, cancellationToken);
            return ResponseContract<Guid>.Created(teamId, "Equipo creado exitosamente");
        }

        public async Task<ResponseContract<TeamSummaryDto>> GetTeamByIdAsync(Guid teamId, CancellationToken cancellationToken = default)
        {
            var team = await teamRepository.GetTeamByIdAsync(teamId, cancellationToken);
            return team is null
                ? ResponseContract<TeamSummaryDto>.NotFound("El equipo no existe.")
                : ResponseContract<TeamSummaryDto>.Ok(team, "Equipo obtenido satisfactoriamente");
        }

        public async Task<ResponseContract<List<TeamSummaryDto>>> GetTeamsForUserAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var teams = await teamRepository.GetTeamsForUserAsync(userId, cancellationToken);
            return ResponseContract<List<TeamSummaryDto>>.Ok(teams, "Equipos obtenidos satisfactoriamente");
        }

        public async Task<ResponseContract<List<TeamMemberDto>>> GetTeamMembersAsync(Guid teamId, Guid? roleId, CancellationToken cancellationToken = default)
        {
            var members = await teamRepository.GetTeamMembersAsync(teamId, roleId, cancellationToken);
            return ResponseContract<List<TeamMemberDto>>.Ok(members, "Usuarios obtenidos satisfactoriamente");
        }

        public async Task<ResponseContract<bool>> AddTeamMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken = default)
        {
            if (!await teamRepository.TeamExistsAsync(teamId, cancellationToken))
                return ResponseContract<bool>.NotFound("El equipo no existe.");

            if (!await teamRepository.UserExistsAsync(userId, cancellationToken))
                return ResponseContract<bool>.NotFound("El usuario no existe.");

            if (await teamRepository.IsUserInTeam(userId, teamId, cancellationToken))
                return ResponseContract<bool>.Conflict("El atleta ya pertenece a este equipo");

            // Equipo de una entidad: sus integrantes los agrega la entidad (al aceptar su invitación).
            if (await teamRepository.TeamOrganizationNameAsync(teamId, cancellationToken) is { } orgName)
                return ResponseContract<bool>.Forbidden(OrgAccess.ManagedByOrganization(orgName));

            await teamRepository.AddTeamMemberAsync(teamId, userId, cancellationToken);
            return ResponseContract<bool>.Created(true, "Miembro agregado exitosamente al equipo");
        }

        public async Task<ResponseContract<bool>> UpdateTeamAsync(RequestUpdateTeamDto requestUpdateTeamDto, CancellationToken cancellationToken = default)
        {
            var (image, imageError) = NormalizeImage(requestUpdateTeamDto.Image);
            if (imageError != null) return ResponseContract<bool>.Invalid(imageError);
            requestUpdateTeamDto.Image = image;

            if (requestUpdateTeamDto.NameTeam != null &&
                requestUpdateTeamDto.NameTeam.Trim().Length is < 3 or > 100)
                return ResponseContract<bool>.Invalid("El nombre del equipo debe tener entre 3 y 100 caracteres.");
            if (requestUpdateTeamDto.Description is { Length: > 500 })
                return ResponseContract<bool>.Invalid("La descripción no puede superar 500 caracteres.");

            if (NormalizeLocation(requestUpdateTeamDto) is { } geoError)
                return ResponseContract<bool>.Invalid(geoError);

            requestUpdateTeamDto.Image = await StoreImageAsync(requestUpdateTeamDto.Image, cancellationToken);
            var updated = await teamRepository.UpdateTeamAsync(requestUpdateTeamDto, cancellationToken);
            if (!updated && imageStore != null) await imageStore.DeleteAsync(requestUpdateTeamDto.Image);
            return updated
                ? ResponseContract<bool>.Ok(true, "Equipo actualizado correctamente")
                : ResponseContract<bool>.NotFound("El equipo no existe.");
        }

        /// <summary>
        /// ES: Valida la ubicación con el catálogo geográfico (ISO 3166 + DIVIPOLA) y deja en el DTO
        /// los códigos y los nombres (Country = país, Region = departamento/estado). Sin códigos
        /// reconoce los textos que envían las versiones anteriores de la app.
        /// </summary>
        private static string? NormalizeLocation(ITeamLocationDto dto)
        {
            var (place, error) = BocciaCoaching.Services.Geo.GeoCatalog.Current!.Normalize(
                dto.CountryCode, dto.SubdivisionCode, dto.MunicipalityCode, dto.City, dto.Country, dto.Region);
            if (error != null) return error;
            dto.CountryCode = place.CountryCode;
            dto.SubdivisionCode = place.SubdivisionCode;
            dto.MunicipalityCode = place.MunicipalityCode;
            dto.City = place.City;
            if (place.CountryName != null) dto.Country = place.CountryName;
            if (place.SubdivisionName != null) dto.Region = place.SubdivisionName;
            return null;
        }

        public Task<ResponseContract<List<StrengthTestSummaryDto>>> GetRecentStatisticsAsync(Guid coachId, Guid teamId)
            => statisticAssessStrength.GetRecentStatistics(coachId, teamId);

        /// <summary>
        /// ES: Valida base64 sin asignar un buffer del tamaño de la cadena (las imágenes pueden pesar MB).
        /// </summary>
        /// <summary>ES: Tamaño máximo de la foto del equipo (igual que la foto de perfil).</summary>
        private const int MaxImageBytes = 2 * 1024 * 1024;

        /// <summary>
        /// ES: Foto del equipo como la de perfil: acepta data URL o base64 de PNG/JPG/WebP (se
        /// comprueba la firma real) de hasta 2 MB y la guarda como base64 sin prefijo. Las URL
        /// http(s) de versiones anteriores se conservan tal cual.
        /// </summary>
        private static (string? Image, string? Error) NormalizeImage(string? image)
        {
            if (string.IsNullOrWhiteSpace(image)) return (null, null);
            var raw = image.Trim();
            // La app devolvió la ruta que recibió: la foto no cambió.
            if (ImageStore.IsPath(raw)) return (null, null);
            if (raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return (raw.Length <= 1000 ? raw : null, raw.Length <= 1000 ? null : "La URL de la imagen es demasiado larga.");

            var comma = raw.IndexOf(',');
            if (raw.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma > 0)
                raw = raw[(comma + 1)..];

            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(raw);
            }
            catch (FormatException)
            {
                return (null, "La imagen no tiene un formato válido.");
            }
            if (bytes.Length == 0) return (null, "La imagen está vacía.");
            if (bytes.Length > MaxImageBytes) return (null, "La imagen supera el máximo de 2 MB.");
            if (BocciaCoaching.Services.BackOffice.TicketAttachmentParser.Sniff(bytes) is null)
                return (null, "La foto debe ser PNG, JPG o WebP.");
            return (Convert.ToBase64String(bytes), null);
        }

        /// <summary>ES: Sube a S3 la foto ya validada y devuelve su ruta; sin S3, o si es una URL, no la cambia.</summary>
        private async Task<string?> StoreImageAsync(string? image, CancellationToken ct)
        {
            if (image is null || imageStore is null || image.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return image;
            var bytes = Convert.FromBase64String(image);
            return await imageStore.TryPutAsync(bytes, ImageUpload.DetectType(bytes)!, ImageStore.Teams, ct) ?? image;
        }
    }
}
