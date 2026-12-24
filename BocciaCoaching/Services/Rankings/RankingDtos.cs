namespace BocciaCoaching.Services.Rankings
{
    // ── Back office ───────────────────────────────────────────────────────

    public sealed class RankingListQuery
    {
        /// <summary>ES: world | country</summary>
        public string? Scope { get; set; }
        public string? Country { get; set; }
        public string? Event { get; set; }
        public string? Branch { get; set; }
    }

    public sealed class SaveRankingRowDto
    {
        public int? Position { get; set; }
        public string? Name { get; set; }
        /// <summary>ES: Código o nombre del país, como venga en el archivo.</summary>
        public string? Country { get; set; }
        public string? Region { get; set; }
        public decimal? Points { get; set; }
    }

    public sealed class SaveRankingDto
    {
        public string? Scope { get; set; }
        public string? Country { get; set; }
        public string? Event { get; set; }
        public string? Branch { get; set; }
        public DateTime? RankingDate { get; set; }
        public string? Source { get; set; }
        public string? SourceUrl { get; set; }
        /// <summary>ES: Solo al crear, o al reemplazar todas las filas de un borrador.</summary>
        public List<SaveRankingRowDto>? Rows { get; set; }
    }

    public sealed class PublishRankingDto
    {
        /// <summary>ES: Avisar a los atletas vinculados cuál es su puesto.</summary>
        public bool Notify { get; set; }
    }

    public sealed class LinkRankingEntryDto
    {
        /// <summary>ES: Cuenta del atleta; null quita el vínculo y deja de sugerirlo.</summary>
        public Guid? UserId { get; set; }
    }

    public sealed class ResolveRankingClaimDto
    {
        public bool Accept { get; set; }
    }

    public class RankingPublicationDto
    {
        public Guid PublicationId { get; set; }
        public string Scope { get; set; } = "world";
        public string? CountryCode { get; set; }
        public string? CountryName { get; set; }
        public string Event { get; set; } = string.Empty;
        public string Branch { get; set; } = "unica";
        public DateTime RankingDate { get; set; }
        public string Source { get; set; } = string.Empty;
        public string? SourceUrl { get; set; }
        public string Status { get; set; } = "draft";
        /// <summary>ES: Es la que ven los usuarios ahora.</summary>
        public bool Current { get; set; }
        public DateTime? PublishedAt { get; set; }
        public int EntryCount { get; set; }
        public int LinkedCount { get; set; }
    }

    public sealed class RankingAccountDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Category { get; set; }
        public string? Place { get; set; }
        public string? Email { get; set; }
    }

    public sealed class AdminRankingEntryDto
    {
        public Guid EntryId { get; set; }
        public int Position { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? CountryCode { get; set; }
        public string? CountryName { get; set; }
        public string? CountryText { get; set; }
        public string? Region { get; set; }
        public decimal? Points { get; set; }
        public int? Movement { get; set; }
        public bool IsNew { get; set; }
        public RankingAccountDto? Linked { get; set; }
        /// <summary>ES: Cuentas que podrían ser esta persona (mismo nombre y país).</summary>
        public List<RankingAccountDto> Suggestions { get; set; } = new();
    }

    public sealed class AdminRankingDetailDto : RankingPublicationDto
    {
        public List<AdminRankingEntryDto> Entries { get; set; } = new();
    }

    public sealed class RankingCountryDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>ES: own (lista propia) | world (tomado del mundial) | none</summary>
        public string Origin { get; set; } = "none";
        public int EventsWithData { get; set; }
        public int EventsTotal { get; set; }
        public DateTime? LastDate { get; set; }
        public int AthletesInList { get; set; }
        public int AthletesInApp { get; set; }
        public int Drafts { get; set; }
    }

    public sealed class RankingClaimDto
    {
        public Guid ClaimId { get; set; }
        public Guid EntryId { get; set; }
        public Guid PublicationId { get; set; }
        public string Scope { get; set; } = "world";
        public string? CountryName { get; set; }
        public string Event { get; set; } = string.Empty;
        public string Branch { get; set; } = "unica";
        public DateTime RankingDate { get; set; }
        public int Position { get; set; }
        public string EntryName { get; set; } = string.Empty;
        public string? EntryCountryName { get; set; }
        public RankingAccountDto Account { get; set; } = new();
        public DateTime CreatedAt { get; set; }
    }

    // ── App ───────────────────────────────────────────────────────────────

    public sealed class RankingSpotDto
    {
        public int Position { get; set; }
        public int Total { get; set; }
        public decimal? Points { get; set; }
        /// <summary>ES: Puestos que subió (+) o bajó (−); null si no hay con qué comparar o es nuevo.</summary>
        public int? Movement { get; set; }
        public bool IsNew { get; set; }
        public DateTime RankingDate { get; set; }
        /// <summary>ES: El país no tiene lista propia: se ordenó según el mundial.</summary>
        public bool FromWorld { get; set; }
    }

    public sealed class MyRankingDto
    {
        public string? CountryCode { get; set; }
        public string? CountryName { get; set; }
        public string? Category { get; set; }
        /// <summary>ES: Prueba individual que le corresponde (bc1…bc4), o null si falta la categoría.</summary>
        public string? Event { get; set; }
        /// <summary>ES: femenina | masculina, o null si falta en el perfil.</summary>
        public string? Branch { get; set; }
        /// <summary>ES: Datos del perfil que faltan: country | category | gender.</summary>
        public List<string> Missing { get; set; } = new();
        public RankingSpotDto? World { get; set; }
        public RankingSpotDto? Country { get; set; }
        /// <summary>ES: Hay al menos un ranking publicado para mostrarle.</summary>
        public bool HasRankings { get; set; }
    }

    public sealed class RankingRowDto
    {
        public Guid EntryId { get; set; }
        public int Position { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? CountryCode { get; set; }
        public string? CountryName { get; set; }
        public string? Region { get; set; }
        public decimal? Points { get; set; }
        public int? Movement { get; set; }
        public bool IsNew { get; set; }
        /// <summary>ES: Es quien consulta (o su país, en parejas y equipos).</summary>
        public bool Mine { get; set; }
        /// <summary>ES: Es atleta de los equipos de quien consulta.</summary>
        public bool MyAthlete { get; set; }
    }

    public sealed class RankingBoardDto
    {
        public string Scope { get; set; } = "world";
        public string? CountryCode { get; set; }
        public string? CountryName { get; set; }
        public string Event { get; set; } = string.Empty;
        public string Branch { get; set; } = "unica";
        /// <summary>ES: Null cuando no hay nada publicado para esa prueba.</summary>
        public DateTime? RankingDate { get; set; }
        public string? Source { get; set; }
        public string? SourceUrl { get; set; }
        public bool FromWorld { get; set; }
        /// <summary>ES: El atleta puede avisar que está en la lista (no aparece vinculado).</summary>
        public bool CanClaim { get; set; }
        /// <summary>ES: Ya avisó y está por confirmar.</summary>
        public bool ClaimPending { get; set; }
        public List<RankingRowDto> Entries { get; set; } = new();
    }

    public sealed class AthleteRankingDto
    {
        public Guid AthleteId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Event { get; set; } = string.Empty;
        public string Branch { get; set; } = "unica";
        public string? CountryName { get; set; }
        public RankingSpotDto Spot { get; set; } = new();
    }
}
