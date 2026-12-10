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
    }

    public sealed class AddBallPointDto
    {
        public double RampHeightCm { get; set; }
        /// <summary>ES: Distancia recorrida en la cancha (cm).</summary>
        public double DistanceCm { get; set; }
        /// <summary>ES: Piso donde se midió: baldosa, taraflex o madera (por defecto baldosa).</summary>
        public string? Floor { get; set; }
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
        Task<ResponseContract<BocciaBallDto>> DeletePointAsync(Guid athleteId, Guid pointId, CancellationToken ct = default);

        /// <summary>ES: Calibración de un atleta vista por su entrenador (solo lectura).</summary>
        Task<ResponseContract<List<BocciaBallDto>>> ListForCoachAsync(Guid coachId, Guid athleteId, CancellationToken ct = default);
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

        public async Task<ResponseContract<List<BocciaBallDto>>> ListForCoachAsync(
            Guid coachId, Guid athleteId, CancellationToken ct = default)
        {
            // Es su atleta si le creó un macrociclo o si comparten un equipo que él entrena.
            var allowed = await context.Macrocycles.AsNoTracking()
                              .AnyAsync(m => m.CoachId == coachId && m.AthleteId == athleteId, ct) ||
                          await context.TeamsUsers.AsNoTracking()
                              .AnyAsync(tu => tu.UserId == athleteId && tu.Status &&
                                              context.Teams.Any(t => t.TeamId == tu.TeamId &&
                                                  (t.CoachId == coachId ||
                                                   context.TeamsUsers.Any(c => c.TeamId == t.TeamId && c.UserId == coachId && c.Status))), ct);
            if (!allowed)
                return ResponseContract<List<BocciaBallDto>>.NotFound("El atleta no existe o no es de tus equipos.");
            return await ListAsync(athleteId, ct);
        }

        public async Task<ResponseContract<List<BocciaBallDto>>> ListAsync(Guid athleteId, CancellationToken ct = default)
        {
            var balls = await context.BocciaBalls.AsNoTracking()
                .Where(b => b.AthleteId == athleteId)
                .Include(b => b.Calibrations)
                .OrderBy(b => b.Color).ThenBy(b => b.CreatedAt)
                .ToListAsync(ct);
            return ResponseContract<List<BocciaBallDto>>.Ok(balls.Select(Map).ToList());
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

            if (ballId is { } id)
            {
                var updated = await context.BocciaBalls
                    .Where(b => b.BocciaBallId == id && b.AthleteId == athleteId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(b => b.Color, color)
                        .SetProperty(b => b.Name, name)
                        .SetProperty(b => b.Notes, notes)
                        .SetProperty(b => b.UpdatedAt, DateTime.Now), ct);
                var reloaded = await FindAsync(athleteId, id, ct);
                if (updated == 0 && reloaded == null) return ResponseContract<BocciaBallDto>.NotFound("La bola no existe.");
                return ResponseContract<BocciaBallDto>.Ok(Map(reloaded!), "Bola actualizada");
            }

            var ball = new BocciaBall
            {
                BocciaBallId = Guid.NewGuid(),
                AthleteId = athleteId,
                Color = color,
                Name = name,
                Notes = notes,
            };
            context.BocciaBalls.Add(ball);
            await context.SaveChangesAsync(ct);
            return ResponseContract<BocciaBallDto>.Ok(Map(ball), "Bola registrada");
        }

        public async Task<ResponseContract<bool>> DeleteAsync(Guid athleteId, Guid ballId, CancellationToken ct = default)
        {
            var owns = await context.BocciaBalls.AsNoTracking()
                .AnyAsync(b => b.BocciaBallId == ballId && b.AthleteId == athleteId, ct);
            if (!owns) return ResponseContract<bool>.NotFound("La bola no existe.");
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
            ball.Selected = selected;
            return ResponseContract<BocciaBallDto>.Ok(Map(ball), selected ? "Bola elegida para jugar" : "Bola fuera del juego");
        }

        public async Task<ResponseContract<BocciaBallDto>> AddPointAsync(
            Guid athleteId, Guid ballId, AddBallPointDto dto, CancellationToken ct = default)
        {
            if (dto.RampHeightCm is <= 0 or > 300)
                return ResponseContract<BocciaBallDto>.Invalid("La altura en la rampa debe estar entre 0 y 300 cm.");
            if (dto.DistanceCm is <= 0 or > 1250)
                return ResponseContract<BocciaBallDto>.Invalid("La distancia debe estar entre 0 y 1.250 cm (el largo de la cancha).");
            var floor = BallFloors.Normalize(dto.Floor);
            if (floor == null)
                return ResponseContract<BocciaBallDto>.Invalid("El piso debe ser baldosa, taraflex o madera.");
            var owns = await context.BocciaBalls.AsNoTracking()
                .AnyAsync(b => b.BocciaBallId == ballId && b.AthleteId == athleteId, ct);
            if (!owns) return ResponseContract<BocciaBallDto>.NotFound("La bola no existe.");

            // INSERT puro: no se toca la fila de la bola, así nada depende del conteo de filas de un UPDATE.
            context.BocciaBallCalibrations.Add(new BocciaBallCalibration
            {
                BocciaBallCalibrationId = Guid.NewGuid(),
                BocciaBallId = ballId,
                RampHeightCm = Math.Round(dto.RampHeightCm, 1),
                DistanceCm = Math.Round(dto.DistanceCm, 1),
                Floor = floor,
            });
            await context.SaveChangesAsync(ct);
            return ResponseContract<BocciaBallDto>.Ok(Map((await FindAsync(athleteId, ballId, ct))!), "Medición guardada");
        }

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
                Points = points.Select(p => new BallPointDto
                {
                    BocciaBallCalibrationId = p.BocciaBallCalibrationId,
                    RampHeightCm = p.RampHeightCm,
                    DistanceCm = p.DistanceCm,
                    MeasuredAt = p.MeasuredAt,
                    Floor = BallFloors.Normalize(p.Floor) ?? BallFloors.Baldosa,
                }).ToList(),
            };

            // Cada piso tiene su propia recta: la bola corre distinto en baldosa, Taraflex o madera,
            // así que nunca se mezclan mediciones de pisos diferentes.
            foreach (var floor in BallFloors.All)
            {
                var ofFloor = points.Where(p => (BallFloors.Normalize(p.Floor) ?? BallFloors.Baldosa) == floor).ToList();
                if (ofFloor.Count == 0) continue;
                var fit = Fit(ofFloor);
                fit.Floor = floor;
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
