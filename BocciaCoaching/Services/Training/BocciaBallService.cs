using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Training
{
    // ── DTOs ─────────────────────────────────────────────────────────

    public sealed class BocciaBallDto
    {
        public Guid BocciaBallId { get; set; }
        public string Color { get; set; } = "roja";
        public string Name { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public bool Selected { get; set; }
        public string? Brand { get; set; }
        public string? Model { get; set; }
        /// <summary>ES: muy_blanda | blanda | media | dura | muy_dura.</summary>
        public string? Hardness { get; set; }
        public double? WeightG { get; set; }
        /// <summary>ES: cuero | sintetico.</summary>
        public string? Cover { get; set; }
        /// <summary>ES: Última vez que entró al juego (null si nunca se registró).</summary>
        public DateTime? InGameSince { get; set; }
        public List<BallPointDto> Points { get; set; } = new();

        /// <summary>ES: Recta distancia = Slope × altura + Intercept (distancia en m, altura en cm).</summary>
        public double? Slope { get; set; }
        public double? Intercept { get; set; }
        /// <summary>ES: Qué tan bien explica la recta las mediciones (0-1; null con menos de 3 puntos).</summary>
        public double? R2 { get; set; }
        public double? MinDistanceCm { get; set; }
        public double? MaxDistanceCm { get; set; }

        /// <summary>ES: Altura estimada para cada distancia objetivo (150 a 1000 cm, cada 50 cm).</summary>
        public List<BallEstimateDto> Estimates { get; set; } = new();

        /// <summary>ES: Calibración separada por piso (solo los pisos con mediciones).</summary>
        public List<BallFloorFitDto> Floors { get; set; } = new();
    }

    /// <summary>ES: Recta y estimaciones de una bola en un piso.</summary>
    public sealed class BallFloorFitDto
    {
        /// <summary>ES: "baldosa", "taraflex" o "madera".</summary>
        public string Floor { get; set; } = BallFloors.Baldosa;
        public int Count { get; set; }
        public double? Slope { get; set; }
        public double? Intercept { get; set; }
        public double? R2 { get; set; }
        public double? MinDistanceCm { get; set; }
        public double? MaxDistanceCm { get; set; }
        public List<BallEstimateDto> Estimates { get; set; } = new();
        /// <summary>ES: Mediciones con la bola fuera en este piso (no cuentan en la recta).</summary>
        public int OutCount { get; set; }
        /// <summary>ES: Altura más baja (cm) desde la que la bola se salió de la cancha en este piso.</summary>
        public double? OutFromHeightCm { get; set; }
    }

    public sealed class BallPointDto
    {
        public Guid BocciaBallCalibrationId { get; set; }
        public double RampHeightCm { get; set; }
        /// <summary>ES: Distancia recorrida en la cancha (cm).</summary>
        public double DistanceCm { get; set; }
        public DateTime MeasuredAt { get; set; }
        /// <summary>ES: Piso donde se midió.</summary>
        public string Floor { get; set; } = BallFloors.Baldosa;
        /// <summary>ES: La bola se salió de la cancha ("Bola fuera"); no cuenta para la recta.</summary>
        public bool IsOut { get; set; }
    }

    public sealed class BallEstimateDto
    {
        /// <summary>ES: Distancia objetivo en la cancha (cm).</summary>
        public double DistanceCm { get; set; }
        public double HeightCm { get; set; }
        /// <summary>ES: La distancia está fuera del rango medido: estimación extrapolada, verificar en pista.</summary>
        public bool Extrapolated { get; set; }
    }

    public sealed class SaveBocciaBallDto
    {
        public string Color { get; set; } = "roja";
        public string Name { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public string? Brand { get; set; }
        public string? Model { get; set; }
        public string? Hardness { get; set; }
        public double? WeightG { get; set; }
        public string? Cover { get; set; }
    }

    // ── Rendimiento por juego de bolas ───────────────────────────────

    /// <summary>ES: Rendimiento del atleta en cada periodo entre cambios de bolas.</summary>
    public sealed class BallPerformanceDto
    {
        /// <summary>ES: Cambios agrupados por día (el más reciente primero).</summary>
        public List<BallChangeDayDto> Changes { get; set; } = new();
        /// <summary>ES: Efectividad de cada evaluación (la más antigua primero).</summary>
        public List<BallEvalPointDto> Evaluations { get; set; } = new();
        /// <summary>ES: Periodos entre cambios (el actual primero).</summary>
        public List<BallPeriodDto> Periods { get; set; } = new();
        /// <summary>ES: Avisos: el rendimiento bajó o subió tras un cambio, o falta evaluar.</summary>
        public List<BallInsightDto> Insights { get; set; } = new();
    }

    public sealed class BallChangeDayDto
    {
        public DateTime Date { get; set; }
        public List<BallChangeItemDto> Items { get; set; } = new();
    }

    public sealed class BallChangeItemDto
    {
        public Guid BocciaBallId { get; set; }
        /// <summary>ES: entra | sale.</summary>
        public string Kind { get; set; } = "entra";
        public string BallName { get; set; } = string.Empty;
        public string Color { get; set; } = "roja";
        public string? Detail { get; set; }
    }

    public sealed class BallEvalPointDto
    {
        public DateTime Date { get; set; }
        /// <summary>ES: fuerza | direccion | saremas.</summary>
        public string Area { get; set; } = string.Empty;
        public double Percent { get; set; }
    }

    public sealed class BallPeriodDto
    {
        /// <summary>ES: Día del cambio que abrió el periodo (null: antes del primer cambio registrado).</summary>
        public DateTime? From { get; set; }
        /// <summary>ES: Día del siguiente cambio (null: periodo actual).</summary>
        public DateTime? To { get; set; }
        public bool Current { get; set; }
        public List<BallInSetDto> Balls { get; set; } = new();
        public List<BallChangeItemDto> Changes { get; set; } = new();
        public List<BallPeriodAreaDto> Areas { get; set; } = new();
        public int Evaluations { get; set; }
    }

    public sealed class BallInSetDto
    {
        public Guid BocciaBallId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Color { get; set; } = "roja";
        public string? Detail { get; set; }
    }

    public sealed class BallPeriodAreaDto
    {
        public string Area { get; set; } = string.Empty;
        public double? Average { get; set; }
        public int Count { get; set; }
        /// <summary>ES: Diferencia en puntos con el periodo anterior (null si no hay con qué comparar).</summary>
        public double? Change { get; set; }
    }

    public sealed class BallInsightDto
    {
        /// <summary>ES: baja | sube | sin_datos.</summary>
        public string Kind { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string Text { get; set; } = string.Empty;
    }

    public sealed class AddBallPointDto
    {
        public double RampHeightCm { get; set; }
        /// <summary>ES: Distancia recorrida en la cancha (cm).</summary>
        public double DistanceCm { get; set; }
        /// <summary>ES: Piso donde se midió: baldosa, taraflex o madera (por defecto baldosa).</summary>
        public string? Floor { get; set; }
        /// <summary>ES: La bola se salió de la cancha. La distancia es opcional en ese caso.</summary>
        public bool IsOut { get; set; }
    }

    public sealed class SetBallSelectedDto
    {
        public bool Selected { get; set; }
    }

    // ── Servicio ─────────────────────────────────────────────────────

    public interface IBocciaBallService
    {
        Task<ResponseContract<List<BocciaBallDto>>> ListAsync(Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<BocciaBallDto>> SaveAsync(Guid athleteId, Guid? ballId, SaveBocciaBallDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteAsync(Guid athleteId, Guid ballId, CancellationToken ct = default);
        Task<ResponseContract<BocciaBallDto>> SetSelectedAsync(Guid athleteId, Guid ballId, bool selected, CancellationToken ct = default);
        Task<ResponseContract<BocciaBallDto>> AddPointAsync(Guid athleteId, Guid ballId, AddBallPointDto dto, CancellationToken ct = default);
        Task<ResponseContract<BocciaBallDto>> UpdatePointAsync(Guid athleteId, Guid pointId, AddBallPointDto dto, CancellationToken ct = default);
        Task<ResponseContract<BocciaBallDto>> DeletePointAsync(Guid athleteId, Guid pointId, CancellationToken ct = default);

        /// <summary>ES: Calibración de un atleta vista por su entrenador (solo lectura).</summary>
        Task<ResponseContract<List<BocciaBallDto>>> ListForCoachAsync(Guid coachId, Guid athleteId, CancellationToken ct = default);

        /// <summary>ES: Rendimiento en evaluaciones con cada juego de bolas.</summary>
        Task<ResponseContract<BallPerformanceDto>> PerformanceAsync(Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<BallPerformanceDto>> PerformanceForCoachAsync(Guid coachId, Guid athleteId, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Calibración de las bocias de un atleta BC3. La bola se suelta en caída libre por la rampa:
    /// la velocidad de salida depende de la altura (v² ∝ h) y el recorrido en la cancha es
    /// proporcional a v², así que la distancia crece casi lineal con la altura. Por eso cada bola
    /// se modela con una recta distancia = a·altura + b ajustada a sus mediciones, y con ella se
    /// estima a qué altura soltarla para que llegue a 150 cm, 200 cm... hasta 1.000 cm.
    ///
    /// Las escrituras usan INSERT puros y ExecuteUpdate/ExecuteDelete: ninguna depende del conteo
    /// de filas afectadas, que en algunos MySQL/MariaDB dispara DbUpdateConcurrencyException (409).
    /// </summary>
    public sealed class BocciaBallService(ApplicationDbContext context) : IBocciaBallService
    {
        public const int MaxSelectedPerColor = 6;

        /// <summary>ES: Distancias objetivo del documento: 150 a 1000 cm cada 50 cm.</summary>
        public static readonly double[] TargetDistances =
            Enumerable.Range(3, 18).Select(i => i * 50.0).ToArray(); // 150, 200, ..., 1000

        private static string? NormalizeColor(string? color) => (color ?? "").Trim().ToLowerInvariant() switch
        {
            "roja" or "rojo" or "red" => "roja",
            "azul" or "blue" => "azul",
            _ => null,
        };

        private async Task<BocciaBall?> FindAsync(Guid athleteId, Guid ballId, CancellationToken ct) =>
            await context.BocciaBalls.AsNoTracking()
                .Include(b => b.Calibrations)
                .FirstOrDefaultAsync(b => b.BocciaBallId == ballId && b.AthleteId == athleteId, ct);

        /// <summary>ES: Es su atleta si le creó un macrociclo o si comparten un equipo que él entrena.</summary>
        private async Task<bool> IsCoachOfAsync(Guid coachId, Guid athleteId, CancellationToken ct) =>
            await context.Macrocycles.AsNoTracking()
                .AnyAsync(m => m.CoachId == coachId && m.AthleteId == athleteId, ct) ||
            await context.TeamsUsers.AsNoTracking()
                .AnyAsync(tu => tu.UserId == athleteId && tu.Status &&
                                context.Teams.Any(t => t.TeamId == tu.TeamId &&
                                    (t.CoachId == coachId ||
                                     context.TeamsUsers.Any(c => c.TeamId == t.TeamId && c.UserId == coachId && c.Status))), ct);

        public async Task<ResponseContract<List<BocciaBallDto>>> ListForCoachAsync(
            Guid coachId, Guid athleteId, CancellationToken ct = default)
        {
            if (!await IsCoachOfAsync(coachId, athleteId, ct))
                return ResponseContract<List<BocciaBallDto>>.NotFound("El atleta no existe o no es de tus equipos.");
            return await ListAsync(athleteId, ct);
        }

        public async Task<ResponseContract<BallPerformanceDto>> PerformanceForCoachAsync(
            Guid coachId, Guid athleteId, CancellationToken ct = default)
        {
            if (!await IsCoachOfAsync(coachId, athleteId, ct))
                return ResponseContract<BallPerformanceDto>.NotFound("El atleta no existe o no es de tus equipos.");
            return await PerformanceAsync(athleteId, ct);
        }

        public async Task<ResponseContract<List<BocciaBallDto>>> ListAsync(Guid athleteId, CancellationToken ct = default)
        {
            var balls = await context.BocciaBalls.AsNoTracking()
                .Where(b => b.AthleteId == athleteId)
                .Include(b => b.Calibrations)
                .OrderBy(b => b.Color).ThenBy(b => b.CreatedAt)
                .ToListAsync(ct);
            // Desde cuándo está cada bola en el juego: su última entrada registrada.
            var since = await context.BocciaBallChanges.AsNoTracking()
                .Where(c => c.AthleteId == athleteId && c.Kind == "entra")
                .GroupBy(c => c.BocciaBallId)
                .Select(g => new { g.Key, Last = g.Max(c => c.ChangedAt) })
                .ToDictionaryAsync(x => x.Key, x => x.Last, ct);
            return ResponseContract<List<BocciaBallDto>>.Ok(balls.Select(b =>
            {
                var dto = Map(b);
                if (b.Selected && since.TryGetValue(b.BocciaBallId, out var d)) dto.InGameSince = d;
                return dto;
            }).ToList());
        }

        public async Task<ResponseContract<BocciaBallDto>> SaveAsync(
            Guid athleteId, Guid? ballId, SaveBocciaBallDto dto, CancellationToken ct = default)
        {
            var color = NormalizeColor(dto.Color);
            if (color == null) return ResponseContract<BocciaBallDto>.Invalid("El color debe ser roja o azul.");
            var name = (dto.Name ?? "").Trim();
            if (name.Length is 0 or > 60) return ResponseContract<BocciaBallDto>.Invalid("Ponle un nombre o apodo a la bola (máximo 60 caracteres).");
            var notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();
            if (notes is { Length: > 200 }) return ResponseContract<BocciaBallDto>.Invalid("Las notas no pueden superar 200 caracteres.");
            var brand = string.IsNullOrWhiteSpace(dto.Brand) ? null : dto.Brand.Trim();
            var model = string.IsNullOrWhiteSpace(dto.Model) ? null : dto.Model.Trim();
            if (brand is { Length: > 60 } || model is { Length: > 60 })
                return ResponseContract<BocciaBallDto>.Invalid("La marca y el modelo no pueden superar 60 caracteres.");
            var hardness = BallSpecs.NormalizeHardness(dto.Hardness);
            if (!string.IsNullOrWhiteSpace(dto.Hardness) && hardness == null)
                return ResponseContract<BocciaBallDto>.Invalid("La dureza debe ser muy blanda, blanda, media, dura o muy dura.");
            var cover = BallSpecs.NormalizeCover(dto.Cover);
            if (!string.IsNullOrWhiteSpace(dto.Cover) && cover == null)
                return ResponseContract<BocciaBallDto>.Invalid("La cubierta debe ser cuero o sintético.");
            double? weight = dto.WeightG is { } w ? Math.Round(w, 1) : null;
            if (weight is <= 150 or > 400)
                return ResponseContract<BocciaBallDto>.Invalid("El peso debe estar entre 150 y 400 g (una bola reglamentaria pesa 275 ± 12 g).");

            if (ballId is { } id)
            {
                var updated = await context.BocciaBalls
                    .Where(b => b.BocciaBallId == id && b.AthleteId == athleteId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(b => b.Color, color)
                        .SetProperty(b => b.Name, name)
                        .SetProperty(b => b.Notes, notes)
                        .SetProperty(b => b.Brand, brand)
                        .SetProperty(b => b.Model, model)
                        .SetProperty(b => b.Hardness, hardness)
                        .SetProperty(b => b.WeightG, weight)
                        .SetProperty(b => b.Cover, cover)
                        .SetProperty(b => b.UpdatedAt, DateTime.Now), ct);
                var reloaded = await FindAsync(athleteId, id, ct);
                if (updated == 0 && reloaded == null) return ResponseContract<BocciaBallDto>.NotFound("La bola no existe.");
                var updatedDto = Map(reloaded!);
                if (reloaded!.Selected)
                    updatedDto.InGameSince = await context.BocciaBallChanges.AsNoTracking()
                        .Where(c => c.BocciaBallId == id && c.Kind == "entra")
                        .MaxAsync(c => (DateTime?)c.ChangedAt, ct);
                return ResponseContract<BocciaBallDto>.Ok(updatedDto, "Bola actualizada");
            }

            var ball = new BocciaBall
            {
                BocciaBallId = Guid.NewGuid(),
                AthleteId = athleteId,
                Color = color,
                Name = name,
                Notes = notes,
                Brand = brand,
                Model = model,
                Hardness = hardness,
                WeightG = weight,
                Cover = cover,
            };
            context.BocciaBalls.Add(ball);
            await context.SaveChangesAsync(ct);
            return ResponseContract<BocciaBallDto>.Ok(Map(ball), "Bola registrada");
        }

        public async Task<ResponseContract<bool>> DeleteAsync(Guid athleteId, Guid ballId, CancellationToken ct = default)
        {
            var ball = await context.BocciaBalls.AsNoTracking()
                .FirstOrDefaultAsync(b => b.BocciaBallId == ballId && b.AthleteId == athleteId, ct);
            if (ball == null) return ResponseContract<bool>.NotFound("La bola no existe.");
            // Si estaba en el juego, su salida queda en el registro de cambios.
            if (ball.Selected) await LogChangeAsync(athleteId, ball, "sale", ct);
            await context.BocciaBallCalibrations.Where(p => p.BocciaBallId == ballId).ExecuteDeleteAsync(ct);
            await context.BocciaBalls.Where(b => b.BocciaBallId == ballId).ExecuteDeleteAsync(ct);
            return ResponseContract<bool>.Ok(true, "Bola eliminada");
        }

        public async Task<ResponseContract<BocciaBallDto>> SetSelectedAsync(
            Guid athleteId, Guid ballId, bool selected, CancellationToken ct = default)
        {
            var ball = await FindAsync(athleteId, ballId, ct);
            if (ball == null) return ResponseContract<BocciaBallDto>.NotFound("La bola no existe.");
            if (selected && !ball.Selected)
            {
                var already = await context.BocciaBalls.AsNoTracking()
                    .CountAsync(b => b.AthleteId == athleteId && b.Color == ball.Color && b.Selected, ct);
                if (already >= MaxSelectedPerColor)
                    return ResponseContract<BocciaBallDto>.Invalid(
                        $"Ya tienes {MaxSelectedPerColor} bolas {ball.Color}s elegidas para jugar. Quita una primero.");
            }
            await context.BocciaBalls.Where(b => b.BocciaBallId == ballId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.Selected, selected)
                    .SetProperty(b => b.UpdatedAt, DateTime.Now), ct);
            if (ball.Selected != selected) await LogChangeAsync(athleteId, ball, selected ? "entra" : "sale", ct);
            ball.Selected = selected;
            var result = Map(ball);
            if (selected)
                result.InGameSince = await context.BocciaBallChanges.AsNoTracking()
                    .Where(c => c.BocciaBallId == ballId && c.Kind == "entra")
                    .MaxAsync(c => (DateTime?)c.ChangedAt, ct);
            return ResponseContract<BocciaBallDto>.Ok(result, selected ? "Bola elegida para jugar" : "Bola fuera del juego");
        }

        public async Task<ResponseContract<BocciaBallDto>> AddPointAsync(
            Guid athleteId, Guid ballId, AddBallPointDto dto, CancellationToken ct = default)
        {
            if (ValidatePoint(dto, out var floor) is { } error) return ResponseContract<BocciaBallDto>.Invalid(error);
            var owns = await context.BocciaBalls.AsNoTracking()
                .AnyAsync(b => b.BocciaBallId == ballId && b.AthleteId == athleteId, ct);
            if (!owns) return ResponseContract<BocciaBallDto>.NotFound("La bola no existe.");

            // INSERT puro: no se toca la fila de la bola, así nada depende del conteo de filas de un UPDATE.
            context.BocciaBallCalibrations.Add(new BocciaBallCalibration
            {
                BocciaBallCalibrationId = Guid.NewGuid(),
                BocciaBallId = ballId,
                RampHeightCm = Math.Round(dto.RampHeightCm, 1),
                DistanceCm = PointDistance(dto),
                Floor = floor!,
                IsOut = dto.IsOut,
            });
            await context.SaveChangesAsync(ct);
            return ResponseContract<BocciaBallDto>.Ok(Map((await FindAsync(athleteId, ballId, ct))!), "Medición guardada");
        }

        /// <summary>ES: Corrige una medición (altura, distancia, piso o "Bola fuera") sin borrarla.</summary>
        public async Task<ResponseContract<BocciaBallDto>> UpdatePointAsync(
            Guid athleteId, Guid pointId, AddBallPointDto dto, CancellationToken ct = default)
        {
            if (ValidatePoint(dto, out var floor) is { } error) return ResponseContract<BocciaBallDto>.Invalid(error);
            var point = await context.BocciaBallCalibrations.AsNoTracking()
                .Where(p => p.BocciaBallCalibrationId == pointId && p.Ball!.AthleteId == athleteId)
                .Select(p => new { p.BocciaBallId })
                .FirstOrDefaultAsync(ct);
            if (point == null) return ResponseContract<BocciaBallDto>.NotFound("La medición no existe.");
            var height = Math.Round(dto.RampHeightCm, 1);
            var distance = PointDistance(dto);
            // ExecuteUpdate: no depende del conteo de filas afectadas (ver nota de la clase).
            await context.BocciaBallCalibrations
                .Where(p => p.BocciaBallCalibrationId == pointId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.RampHeightCm, height)
                    .SetProperty(p => p.DistanceCm, distance)
                    .SetProperty(p => p.Floor, floor!)
                    .SetProperty(p => p.IsOut, dto.IsOut), ct);
            return ResponseContract<BocciaBallDto>.Ok(Map((await FindAsync(athleteId, point.BocciaBallId, ct))!), "Medición actualizada");
        }

        /// <summary>ES: Valida una medición; devuelve el error o null y el piso normalizado.</summary>
        private static string? ValidatePoint(AddBallPointDto dto, out string? floor)
        {
            floor = BallFloors.Normalize(dto.Floor);
            if (dto.RampHeightCm is <= 0 or > 300) return "La altura en la rampa debe estar entre 0 y 300 cm.";
            // Con la bola fuera la distancia es opcional (0 = no se midió).
            if (dto.IsOut ? dto.DistanceCm is < 0 or > 1250 : dto.DistanceCm is <= 0 or > 1250)
                return "La distancia debe estar entre 0 y 1.250 cm (el largo de la cancha).";
            if (floor == null) return "El piso debe ser baldosa, taraflex o madera.";
            return null;
        }

        private static double PointDistance(AddBallPointDto dto) => Math.Round(Math.Max(0, dto.DistanceCm), 1);

        public async Task<ResponseContract<BocciaBallDto>> DeletePointAsync(
            Guid athleteId, Guid pointId, CancellationToken ct = default)
        {
            var point = await context.BocciaBallCalibrations.AsNoTracking()
                .Where(p => p.BocciaBallCalibrationId == pointId && p.Ball!.AthleteId == athleteId)
                .Select(p => new { p.BocciaBallId })
                .FirstOrDefaultAsync(ct);
            if (point == null) return ResponseContract<BocciaBallDto>.NotFound("La medición no existe.");
            await context.BocciaBallCalibrations
                .Where(p => p.BocciaBallCalibrationId == pointId)
                .ExecuteDeleteAsync(ct);
            return ResponseContract<BocciaBallDto>.Ok(Map((await FindAsync(athleteId, point.BocciaBallId, ct))!), "Medición eliminada");
        }

        /// <summary>
        /// ES: Registra que la bola entró o salió del juego. Si el mismo día había hecho lo contrario
        /// (la eligió y se arrepintió), ambos se anulan y no queda un cambio falso.
        /// </summary>
        private async Task LogChangeAsync(Guid athleteId, BocciaBall ball, string kind, CancellationToken ct)
        {
            var today = DateTime.Today;
            var opposite = kind == "entra" ? "sale" : "entra";
            var undone = await context.BocciaBallChanges
                .Where(c => c.AthleteId == athleteId && c.BocciaBallId == ball.BocciaBallId &&
                            c.Kind == opposite && c.ChangedAt >= today)
                .ExecuteDeleteAsync(ct);
            if (undone > 0) return;
            context.BocciaBallChanges.Add(new BocciaBallChange
            {
                BocciaBallChangeId = Guid.NewGuid(),
                AthleteId = athleteId,
                BocciaBallId = ball.BocciaBallId,
                Kind = kind,
                BallName = ball.Name.Length > 60 ? ball.Name[..60] : ball.Name,
                Color = ball.Color,
                Detail = BallSpecs.Summary(ball) is { } d && d.Length > 140 ? d[..140] : BallSpecs.Summary(ball),
                ChangedAt = DateTime.Now,
            });
            await context.SaveChangesAsync(ct);
        }

        // ── Rendimiento por juego de bolas ───────────────────────────

        private static readonly string[] MonthsEs =
            ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

        private static string Day(DateTime d) => $"{d.Day} {MonthsEs[d.Month - 1]}";

        private static string AreaLabel(string area) => area switch
        {
            "fuerza" => "control de fuerza",
            "direccion" => "control de dirección",
            _ => "SAREMAS+",
        };

        /// <summary>ES: "entró R6 (Mega Boccia · muy dura), salió R3 (Ultimate · blanda)".</summary>
        private static string Describe(IEnumerable<BallChangeItemDto> items)
        {
            string One(BallChangeItemDto i) => i.Detail == null ? i.BallName : $"{i.BallName} ({i.Detail})";
            var parts = new List<string>();
            var ins = items.Where(i => i.Kind == "entra").ToList();
            var outs = items.Where(i => i.Kind == "sale").ToList();
            if (ins.Count > 0) parts.Add((ins.Count == 1 ? "entró " : "entraron ") + string.Join(", ", ins.Select(One)));
            if (outs.Count > 0) parts.Add((outs.Count == 1 ? "salió " : "salieron ") + string.Join(", ", outs.Select(One)));
            return string.Join("; ", parts);
        }

        public async Task<ResponseContract<BallPerformanceDto>> PerformanceAsync(Guid athleteId, CancellationToken ct = default)
        {
            var dto = new BallPerformanceDto();

            // Evaluaciones: control de fuerza, control de dirección y SAREMAS+ (0-100 %).
            var strength = await context.StrengthStatistics.AsNoTracking()
                .Where(s => s.AthleteId == athleteId && s.AssessStrength != null)
                .Select(s => new { Date = s.AssessStrength!.EvaluationDate, Pct = s.EffectivenessPercentage })
                .ToListAsync(ct);
            var direction = await context.DirectionStatistics.AsNoTracking()
                .Where(s => s.AthleteId == athleteId && s.AssessDirection != null)
                .Select(s => new { Date = s.AssessDirection!.EvaluationDate, Pct = s.EffectivenessPercentage })
                .ToListAsync(ct);
            var saremas = await context.SaremasThrows.AsNoTracking()
                .Where(t => t.AthleteId == athleteId && t.Status &&
                            t.SaremasEvaluation != null && t.SaremasEvaluation.State == "Completed")
                .GroupBy(t => new { t.SaremasEvalId, t.SaremasEvaluation!.EvaluationDate })
                .Select(g => new { Date = g.Key.EvaluationDate, Avg = g.Average(t => t.ScoreValue ?? t.ScoreObtained) })
                .ToListAsync(ct);
            dto.Evaluations = strength.Select(s => new BallEvalPointDto { Date = s.Date, Area = "fuerza", Percent = Math.Round(s.Pct, 1) })
                .Concat(direction.Select(s => new BallEvalPointDto { Date = s.Date, Area = "direccion", Percent = Math.Round(s.Pct, 1) }))
                .Concat(saremas.Select(s => new BallEvalPointDto { Date = s.Date, Area = "saremas", Percent = Math.Round(s.Avg / 5.0 * 100, 1) }))
                .OrderBy(e => e.Date)
                .ToList();

            // Cambios de bolas, agrupados por día.
            var changes = await context.BocciaBallChanges.AsNoTracking()
                .Where(c => c.AthleteId == athleteId)
                .OrderBy(c => c.ChangedAt)
                .ToListAsync(ct);
            var days = changes.GroupBy(c => c.ChangedAt.Date).OrderBy(g => g.Key).ToList();
            dto.Changes = days.AsEnumerable().Reverse().Select(g => new BallChangeDayDto
            {
                Date = g.Key,
                Items = g.Select(c => new BallChangeItemDto
                {
                    BocciaBallId = c.BocciaBallId, Kind = c.Kind, BallName = c.BallName, Color = c.Color, Detail = c.Detail,
                }).ToList(),
            }).ToList();

            // Bolas actuales y datos de las que ya no existen (tomados del registro).
            var balls = await context.BocciaBalls.AsNoTracking().Where(b => b.AthleteId == athleteId).ToListAsync(ct);
            var info = new Dictionary<Guid, BallInSetDto>();
            foreach (var c in changes)
                info[c.BocciaBallId] = new BallInSetDto { BocciaBallId = c.BocciaBallId, Name = c.BallName, Color = c.Color, Detail = c.Detail };
            foreach (var b in balls)
                info[b.BocciaBallId] = new BallInSetDto { BocciaBallId = b.BocciaBallId, Name = b.Name, Color = b.Color, Detail = BallSpecs.Summary(b) };

            // Reconstruye el juego de cada periodo desde el actual hacia atrás.
            var set = balls.Where(b => b.Selected).Select(b => b.BocciaBallId).ToHashSet();
            var raw = new List<(DateTime? From, DateTime? To, HashSet<Guid> Set, List<BallChangeItemDto> Items)>();
            DateTime? to = null;
            for (var i = days.Count - 1; i >= 0; i--)
            {
                var items = dto.Changes[days.Count - 1 - i].Items;
                raw.Add((days[i].Key, to, new HashSet<Guid>(set), items));
                foreach (var c in days[i])
                {
                    if (c.Kind == "entra") set.Remove(c.BocciaBallId);
                    else if (c.Kind == "sale") set.Add(c.BocciaBallId);
                }
                to = days[i].Key;
            }
            raw.Add((null, to, set, new List<BallChangeItemDto>()));

            var areas = new[] { "fuerza", "direccion", "saremas" };
            foreach (var (from, until, ids, items) in raw)
            {
                var evals = dto.Evaluations
                    .Where(e => (from == null || e.Date >= from) && (until == null || e.Date < until))
                    .ToList();
                dto.Periods.Add(new BallPeriodDto
                {
                    From = from,
                    To = until,
                    Current = until == null,
                    Changes = items,
                    Evaluations = evals.Select(e => e.Date.Date).Distinct().Count(),
                    Balls = ids.Where(info.ContainsKey).Select(id => info[id])
                        .OrderBy(b => b.Color).ThenBy(b => b.Name).ToList(),
                    Areas = areas.Select(a =>
                    {
                        var ofArea = evals.Where(e => e.Area == a).ToList();
                        return new BallPeriodAreaDto
                        {
                            Area = a,
                            Count = ofArea.Count,
                            Average = ofArea.Count == 0 ? null : Math.Round(ofArea.Average(e => e.Percent), 1),
                        };
                    }).ToList(),
                });
            }
            // Diferencia de cada periodo con el anterior (el siguiente en la lista).
            for (var i = 0; i < dto.Periods.Count - 1; i++)
                foreach (var area in dto.Periods[i].Areas)
                {
                    var prev = dto.Periods[i + 1].Areas.First(a => a.Area == area.Area);
                    if (area.Average != null && prev.Average != null)
                        area.Change = Math.Round(area.Average.Value - prev.Average.Value, 1);
                }
            // El periodo previo al primer cambio solo interesa si tiene evaluaciones.
            if (dto.Periods.Count > 1 && dto.Periods[^1].Evaluations == 0) dto.Periods.RemoveAt(dto.Periods.Count - 1);

            // Avisos de los últimos cambios.
            const double threshold = 5;
            foreach (var (period, index) in dto.Periods.Select((p, i) => (p, i)).Where(x => x.p.From != null).Take(3))
            {
                var what = Describe(period.Changes);
                if (period.Evaluations == 0)
                {
                    if (index == 0)
                        dto.Insights.Add(new BallInsightDto
                        {
                            Kind = "sin_datos",
                            Date = period.From!.Value,
                            Text = $"Aún no hay evaluaciones desde el cambio del {Day(period.From!.Value)} ({what}). " +
                                   "Haz una evaluación para saber cómo te va con estas bolas.",
                        });
                    continue;
                }
                var downs = period.Areas.Where(a => a.Change <= -threshold).ToList();
                var ups = period.Areas.Where(a => a.Change >= threshold).ToList();
                var prevAreas = index + 1 < dto.Periods.Count ? dto.Periods[index + 1].Areas : null;
                string Pts(BallPeriodAreaDto a)
                {
                    var before = prevAreas?.First(p => p.Area == a.Area).Average;
                    return $"{AreaLabel(a.Area)} {(a.Change < 0 ? "bajó" : "subió")} {Math.Abs(a.Change!.Value):0.#} pts" +
                           (before == null ? "" : $" ({before:0.#} → {a.Average:0.#} %)");
                }
                if (downs.Count > 0)
                    dto.Insights.Add(new BallInsightDto
                    {
                        Kind = "baja",
                        Date = period.From!.Value,
                        Text = $"Desde el cambio del {Day(period.From!.Value)} ({what}): " + string.Join(", ", downs.Select(Pts)) + ".",
                    });
                if (ups.Count > 0)
                    dto.Insights.Add(new BallInsightDto
                    {
                        Kind = "sube",
                        Date = period.From!.Value,
                        Text = $"Con el cambio del {Day(period.From!.Value)} ({what}): " + string.Join(", ", ups.Select(Pts)) + ".",
                    });
            }
            return ResponseContract<BallPerformanceDto>.Ok(dto);
        }

        // ── Modelo ───────────────────────────────────────────────────

        private static BocciaBallDto Map(BocciaBall b)
        {
            var points = b.Calibrations.OrderBy(p => p.RampHeightCm).ToList();
            var dto = new BocciaBallDto
            {
                BocciaBallId = b.BocciaBallId,
                Color = b.Color,
                Name = b.Name,
                Notes = b.Notes,
                Selected = b.Selected,
                Brand = b.Brand,
                Model = b.Model,
                Hardness = b.Hardness,
                WeightG = b.WeightG,
                Cover = b.Cover,
                Points = points.Select(p => new BallPointDto
                {
                    BocciaBallCalibrationId = p.BocciaBallCalibrationId,
                    RampHeightCm = p.RampHeightCm,
                    DistanceCm = p.DistanceCm,
                    MeasuredAt = p.MeasuredAt,
                    Floor = BallFloors.Normalize(p.Floor) ?? BallFloors.Baldosa,
                    IsOut = p.IsOut,
                }).ToList(),
            };

            // Cada piso tiene su propia recta: la bola corre distinto en baldosa, Taraflex o madera,
            // así que nunca se mezclan mediciones de pisos diferentes.
            foreach (var floor in BallFloors.All)
            {
                var ofFloor = points.Where(p => (BallFloors.Normalize(p.Floor) ?? BallFloors.Baldosa) == floor).ToList();
                if (ofFloor.Count == 0) continue;
                // Las mediciones con la bola fuera no entran en la recta: solo dicen desde qué altura se sale.
                var fit = Fit(ofFloor.Where(p => !p.IsOut).ToList());
                fit.Floor = floor;
                var outs = ofFloor.Where(p => p.IsOut).ToList();
                fit.OutCount = outs.Count;
                fit.OutFromHeightCm = outs.Count == 0 ? null : outs.Min(p => p.RampHeightCm);
                dto.Floors.Add(fit);
            }

            // Compatibilidad: los campos de primer nivel usan el piso con más mediciones.
            var main = dto.Floors.OrderByDescending(f => f.Count).FirstOrDefault();
            if (main != null)
            {
                dto.Slope = main.Slope;
                dto.Intercept = main.Intercept;
                dto.R2 = main.R2;
                dto.MinDistanceCm = main.MinDistanceCm;
                dto.MaxDistanceCm = main.MaxDistanceCm;
                dto.Estimates = main.Estimates;
            }
            return dto;
        }

        /// <summary>ES: Ajusta la recta distancia = a·altura + b a las mediciones de un piso.</summary>
        private static BallFloorFitDto Fit(List<BocciaBallCalibration> points)
        {
            var dto = new BallFloorFitDto { Count = points.Count };
            if (points.Count == 0) return dto;

            double a, bIntercept;
            if (points.Count == 1)
            {
                // Un solo punto: recta por el origen (sin altura no hay recorrido).
                a = points[0].DistanceCm / points[0].RampHeightCm;
                bIntercept = 0;
            }
            else
            {
                var mh = points.Average(p => p.RampHeightCm);
                var md = points.Average(p => p.DistanceCm);
                var sxx = points.Sum(p => (p.RampHeightCm - mh) * (p.RampHeightCm - mh));
                var sxy = points.Sum(p => (p.RampHeightCm - mh) * (p.DistanceCm - md));
                a = sxx > 0 ? sxy / sxx : 0;
                bIntercept = md - a * mh;
                // Pendiente nula o negativa (mediciones contradictorias): recta por el origen con el promedio.
                if (a <= 0)
                {
                    a = points.Sum(p => p.RampHeightCm * p.DistanceCm) / points.Sum(p => p.RampHeightCm * p.RampHeightCm);
                    bIntercept = 0;
                }
                if (points.Count >= 3 && sxx > 0)
                {
                    var syy = points.Sum(p => (p.DistanceCm - md) * (p.DistanceCm - md));
                    dto.R2 = syy <= 0 ? 1 : Math.Round(Math.Clamp(sxy * sxy / (sxx * syy), 0, 1), 2);
                }
            }
            if (a <= 0) return dto;

            dto.Slope = Math.Round(a, 4);
            dto.Intercept = Math.Round(bIntercept, 3);
            dto.MinDistanceCm = points.Min(p => p.DistanceCm);
            dto.MaxDistanceCm = points.Max(p => p.DistanceCm);
            foreach (var target in TargetDistances)
            {
                var h = (target - bIntercept) / a;
                if (h <= 0) continue;
                dto.Estimates.Add(new BallEstimateDto
                {
                    DistanceCm = target,
                    HeightCm = Math.Round(h, 1),
                    Extrapolated = target < dto.MinDistanceCm - 25 || target > dto.MaxDistanceCm + 25,
                });
            }
            return dto;
        }
    }
}
