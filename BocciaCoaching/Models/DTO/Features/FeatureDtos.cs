namespace BocciaCoaching.Models.DTO.Features
{
    /// <summary>ES: Funcionalidad del catálogo (GET /api/v1/features/catalog).</summary>
    public class FeatureDto
    {
        public string Key { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Group { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsCore { get; set; }

        /// <summary>ES: Revisión del catálogo en que se agregó (el back office marca como "Nueva" las posteriores al plan).</summary>
        public int Since { get; set; } = 1;

        /// <summary>
        /// ES: Disponible en la app. Si el administrador la apaga, no se ofrece en los planes y no aparece
        /// en la app para nadie. Las fijas (<see cref="IsCore"/>) siempre están disponibles.
        /// </summary>
        public bool Available { get; set; } = true;
    }

    /// <summary>ES: PUT /api/v1/features/{key}/availability</summary>
    public class FeatureAvailabilityDto
    {
        public bool Available { get; set; }
    }

    /// <summary>ES: Plan resumido, para invitar a cambiar de plan.</summary>
    public class FeaturePlanDto
    {
        public Guid SubscriptionTypeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal MonthlyPrice { get; set; }
        public decimal? AnnualPrice { get; set; }

        /// <summary>ES: Precio en pesos colombianos (null si el plan solo tiene precio en dólares).</summary>
        public decimal? MonthlyPriceCop { get; set; }
        public decimal? AnnualPriceCop { get; set; }

        /// <summary>ES: coach | athlete | organization; null = los dos roles.</summary>
        public string? Audience { get; set; }
        public bool IsDefault { get; set; }
    }

    /// <summary>ES: Funcionalidad con su estado para el usuario autenticado.</summary>
    public class UserFeatureDto : FeatureDto
    {
        public bool Enabled { get; set; }

        /// <summary>ES: Apagada para toda la app: no se muestra (ni con candado).</summary>
        public bool Hidden { get; set; }

        /// <summary>ES: Planes activos que la incluyen (vacío si ya la tiene o si es core).</summary>
        public List<FeaturePlanDto> AvailableIn { get; set; } = new();
    }

    /// <summary>ES: GET /api/v1/features/me</summary>
    public class MyFeaturesDto
    {
        /// <summary>ES: Plan que se aplica (suscripción activa o el plan por defecto). Null si no hay planes.</summary>
        public FeaturePlanDto? Plan { get; set; }

        /// <summary>ES: Vencimiento de la suscripción (UTC). Null = sin vencimiento o plan por defecto sin suscripción.</summary>
        public DateTime? PlanEndDate { get; set; }

        /// <summary>ES: La suscripción es un período de prueba.</summary>
        public bool PlanIsTrial { get; set; }

        /// <summary>ES: false = el plan no tiene matriz configurada y todo está habilitado.</summary>
        public bool PlanConfigured { get; set; }

        /// <summary>ES: Funcionalidades de los roles del usuario (Coach y/o Athlete).</summary>
        public List<UserFeatureDto> Features { get; set; } = new();
    }
}
