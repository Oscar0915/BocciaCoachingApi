using System.Text.Json;
using System.Text.RegularExpressions;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Services.Geo;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Organizations
{
    /// <summary>
    /// ES: Perfil de la entidad: identidad, ubicación y contacto, datos legales, representante legal y afiliaciones.
    /// Pensado para cualquier país: la ubicación usa el catálogo geográfico (ISO 3166) y la identificación fiscal
    /// y el documento del representante son texto libre con el tipo que corresponda a cada país.
    /// </summary>
    public sealed partial class OrganizationService
    {
        private const int MaxLogoBytes = 2 * 1024 * 1024;
        private static readonly Regex PhonePattern = new(@"^\+?[0-9][0-9 ()\-\.]{5,28}$", RegexOptions.Compiled);
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        /// <summary>ES: El logo se guarda como data URL; los valores antiguos en base64 se asumen PNG.</summary>
        private static string? LogoUrl(string? logo) =>
            string.IsNullOrEmpty(logo) ? null
            : logo.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ? logo
            : $"data:image/png;base64,{logo}";

        /// <summary>ES: Logo como data URL, esté en S3 o en la base de datos.</summary>
        internal static async Task<string?> LogoAsync(ImageStore? store, string? logo, CancellationToken ct) =>
            !ImageStore.IsPath(logo) ? LogoUrl(logo) : store is null ? null : await store.DataUrlAsync(logo!, ct);

        private async Task<OrganizationProfileDto> ToProfileAsync(Organization o, CancellationToken ct)
        {
            var dto = ToProfile(o);
            dto.Logo = await LogoAsync(imageStore, o.Logo, ct);
            return dto;
        }

        private static List<OrgAffiliationDto> Affiliations(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new();
            try { return JsonSerializer.Deserialize<List<OrgAffiliationDto>>(json, Json) ?? new(); }
            catch { return new(); }
        }

        private static OrganizationProfileDto ToProfile(Organization o) => new()
        {
            OrganizationId = o.OrganizationId,
            Name = o.Name,
            Kind = o.Kind,
            ShortName = o.ShortName,
            Description = o.Description,
            Website = o.Website,
            Social = o.Social,
            CountryCode = o.CountryCode,
            CountryName = o.Country,
            SubdivisionCode = o.SubdivisionCode,
            SubdivisionName = o.SubdivisionName,
            MunicipalityCode = o.MunicipalityCode,
            MunicipalityName = o.MunicipalityName,
            City = o.City,
            PostalCode = o.PostalCode,
            Address = o.Address,
            ContactEmail = o.ContactEmail,
            Phone = o.Phone,
            LegalName = o.LegalName,
            TaxIdType = o.TaxIdType,
            TaxId = o.TaxId,
            RegistryNumber = o.RegistryNumber,
            RegistryIssuer = o.RegistryIssuer,
            FoundedOn = o.FoundedOn is { } f ? DateTime.SpecifyKind(f, DateTimeKind.Utc) : null,
            RepName = o.RepName,
            RepTitle = o.RepTitle,
            RepDocType = o.RepDocType,
            RepDocNumber = o.RepDocNumber,
            Affiliations = Affiliations(o.AffiliationsJson),
            LegalComplete = !string.IsNullOrWhiteSpace(o.LegalName) && !string.IsNullOrWhiteSpace(o.TaxId) &&
                            !string.IsNullOrWhiteSpace(o.RepName),
            UpdatedAt = o.UpdatedAt is { } u ? DateTime.SpecifyKind(u, DateTimeKind.Utc) : null,
        };

        public async Task<ResponseContract<OrganizationProfileDto>> ProfileAsync(Guid userId, Guid orgId, CancellationToken ct = default)
        {
            var org = await AdministeredAsync(userId, orgId, ct);
            return org == null
                ? ResponseContract<OrganizationProfileDto>.Forbidden("No administras esta entidad.")
                : ResponseContract<OrganizationProfileDto>.Ok(await ToProfileAsync(org, ct));
        }

        public async Task<ResponseContract<OrganizationProfileDto>> AdminProfileAsync(Guid orgId, CancellationToken ct = default)
        {
            var org = await context.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.OrganizationId == orgId, ct);
            return org == null
                ? ResponseContract<OrganizationProfileDto>.NotFound("La entidad no existe.")
                : ResponseContract<OrganizationProfileDto>.Ok(await ToProfileAsync(org, ct));
        }

        public async Task<ResponseContract<OrganizationProfileDto>> SaveProfileAsync(Guid userId, Guid orgId, SaveOrganizationProfileDto dto, CancellationToken ct = default)
        {
            var org = await AdministeredAsync(userId, orgId, ct);
            if (org == null) return ResponseContract<OrganizationProfileDto>.Forbidden("No administras esta entidad.");

            var name = Clean(dto.Name, 120);
            if (name == null || name.Length < 3) return ResponseContract<OrganizationProfileDto>.Invalid("Escribe el nombre de la entidad (mínimo 3 letras).");
            var kind = (dto.Kind ?? org.Kind).Trim().ToLowerInvariant();
            if (!Kinds.Contains(kind)) return ResponseContract<OrganizationProfileDto>.Invalid("Elige el tipo de entidad.");

            var email = Clean(dto.ContactEmail, 200);
            if (email != null && CleanEmail(email) == null) return ResponseContract<OrganizationProfileDto>.Invalid("El correo de contacto no es válido.");
            var phone = Clean(dto.Phone, 30);
            if (phone != null && !PhonePattern.IsMatch(phone))
                return ResponseContract<OrganizationProfileDto>.Invalid("Escribe el teléfono con el indicativo del país, por ejemplo +57 300 000 0000.");
            var website = Clean(dto.Website, 300);
            if (website != null)
            {
                if (!website.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !website.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    website = "https://" + website;
                if (!Uri.TryCreate(website, UriKind.Absolute, out var uri) || !uri.Host.Contains('.'))
                    return ResponseContract<OrganizationProfileDto>.Invalid("El sitio web no es válido.");
            }
            if (dto.FoundedOn is { } founded && (founded.Year < 1800 || founded.Date > DateTime.UtcNow.Date.AddDays(1)))
                return ResponseContract<OrganizationProfileDto>.Invalid("Revisa la fecha de constitución.");

            var affiliations = (dto.Affiliations ?? new())
                .Select(a => new OrgAffiliationDto { Name = Clean(a.Name, 120) ?? "", Kind = Clean(a.Kind, 60), Code = Clean(a.Code, 40) })
                .Where(a => a.Name.Length > 0)
                .Take(15)
                .ToList();

            // Ubicación con el catálogo geográfico (ISO 3166 y divisiones de cada país).
            if (!string.IsNullOrWhiteSpace(dto.CountryCode))
            {
                var (place, geoError) = GeoCatalog.Current!.Normalize(dto.CountryCode, dto.SubdivisionCode, dto.MunicipalityCode, dto.City);
                if (geoError != null) return ResponseContract<OrganizationProfileDto>.Invalid(geoError);
                org.CountryCode = place.CountryCode;
                org.Country = place.CountryName ?? org.Country;
                org.SubdivisionCode = place.SubdivisionCode;
                org.SubdivisionName = place.SubdivisionName;
                org.MunicipalityCode = place.MunicipalityCode;
                org.MunicipalityName = place.MunicipalityName;
                org.City = Clean(place.City, 80);
            }
            else
            {
                org.CountryCode = null;
                org.SubdivisionCode = null;
                org.SubdivisionName = null;
                org.MunicipalityCode = null;
                org.MunicipalityName = null;
                org.City = null;
            }

            var previousLogo = org.Logo;
            if (dto.RemoveLogo) org.Logo = null;
            else if (!string.IsNullOrWhiteSpace(dto.Logo))
            {
                var raw = dto.Logo.Trim();
                var comma = raw.IndexOf(',');
                if (raw.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma > 0) raw = raw[(comma + 1)..];
                byte[] bytes;
                try { bytes = Convert.FromBase64String(raw); }
                catch { return ResponseContract<OrganizationProfileDto>.Invalid("El logo no tiene un formato válido."); }
                if (bytes.Length == 0 || bytes.Length > MaxLogoBytes) return ResponseContract<OrganizationProfileDto>.Invalid("El logo debe pesar máximo 2 MB.");
                var type = TicketAttachmentParser.Sniff(bytes);
                if (type is not ("image/png" or "image/jpeg" or "image/webp"))
                    return ResponseContract<OrganizationProfileDto>.Invalid("El logo debe ser PNG, JPG o WebP.");
                org.Logo = (imageStore is null ? null : await imageStore.TryPutAsync(bytes, type, ImageStore.Organizations, ct))
                    ?? $"data:{type};base64,{Convert.ToBase64String(bytes)}";
            }

            org.Name = name;
            org.Kind = kind;
            org.ShortName = Clean(dto.ShortName, 20);
            org.Description = Clean(dto.Description, 1000);
            org.Website = website;
            org.Social = Clean(dto.Social, 200);
            org.PostalCode = Clean(dto.PostalCode, 20);
            org.Address = Clean(dto.Address, 200);
            org.ContactEmail = email?.ToLowerInvariant();
            org.Phone = phone;
            org.LegalName = Clean(dto.LegalName, 200);
            org.TaxIdType = Clean(dto.TaxIdType, 40);
            org.TaxId = Clean(dto.TaxId, 40);
            org.RegistryNumber = Clean(dto.RegistryNumber, 80);
            org.RegistryIssuer = Clean(dto.RegistryIssuer, 120);
            org.FoundedOn = dto.FoundedOn?.Date;
            org.RepName = Clean(dto.RepName, 120);
            org.RepTitle = Clean(dto.RepTitle, 80);
            org.RepDocType = Clean(dto.RepDocType, 40);
            org.RepDocNumber = Clean(dto.RepDocNumber, 40);
            org.AffiliationsJson = affiliations.Count == 0 ? null : JsonSerializer.Serialize(affiliations, Json);
            org.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            if (imageStore != null && previousLogo != org.Logo) await imageStore.DeleteAsync(previousLogo);
            return ResponseContract<OrganizationProfileDto>.Ok(await ToProfileAsync(org, ct), "Perfil de la entidad guardado");
        }
    }
}
