using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Planning
{
    // ── DTOs ─────────────────────────────────────────────────────────

    public sealed class BankExerciseDto
    {
        /// <summary>ES: Guid de un ejercicio propio, o "coa:{componente}:{código}" para los del Modelo COA.</summary>
        public string Id { get; set; } = string.Empty;
        public string ComponentKey { get; set; } = string.Empty;
        public string ComponentName { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Objective { get; set; }
        public string? Description { get; set; }
        /// <summary>ES: coa | brasil | espana | propio | otro.</summary>
        public string Method { get; set; } = "coa";
        public List<string> Modalities { get; set; } = new();
        public List<string> Categories { get; set; } = new();
        /// <summary>ES: basico | intermedio | avanzado.</summary>
        public string Level { get; set; } = "intermedio";
        public int? DefaultThrows { get; set; }
        public int? ThrowsPerSet { get; set; }
        public string? GoalMode { get; set; }
        public int? MinHitsPerSet { get; set; }
        public int? TargetHits { get; set; }
        public string? Modality { get; set; }
        public int? Box { get; set; }
        public string? Distance { get; set; }
        public double? Meters { get; set; }
        public int? JackX { get; set; }
        public int? JackY { get; set; }
        /// <summary>ES: privado | equipo | publico (los del Modelo COA: publico).</summary>
        public string Visibility { get; set; } = BankExercise.Public;
        public Guid? TeamId { get; set; }
        public string? TeamName { get; set; }
        /// <summary>ES: Jugada para animar (JSON). Null = animación genérica.</summary>
        public string? PlayJson { get; set; }
        /// <summary>ES: "Modelo COA" o el nombre de quien lo creó.</summary>
        public string Author { get; set; } = string.Empty;
        /// <summary>ES: Base del Modelo COA (solo el administrador la edita, en el back office).</summary>
        public bool IsBase { get; set; }
        /// <summary>ES: Base del Modelo COA cambiada por el administrador (no es la de fábrica).</summary>
        public bool IsCustomized { get; set; }
        public bool IsMine { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public sealed class SaveBankExerciseDto
    {
        public string ComponentKey { get; set; } = string.Empty;
        public string? Code { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Objective { get; set; }
        public string? Description { get; set; }
        public string? Method { get; set; }
        public List<string>? Modalities { get; set; }
        public List<string>? Categories { get; set; }
        public string? Level { get; set; }
        public int? DefaultThrows { get; set; }
        public int? ThrowsPerSet { get; set; }
        public string? GoalMode { get; set; }
        public int? MinHitsPerSet { get; set; }
        public int? TargetHits { get; set; }
        public string? Modality { get; set; }
        public int? Box { get; set; }
        public string? Distance { get; set; }
        public double? Meters { get; set; }
        public int? JackX { get; set; }
        public int? JackY { get; set; }
        public string? Visibility { get; set; }
        /// <summary>ES: Equipo con el que se comparte (visibilidad "equipo").</summary>
        public Guid? TeamId { get; set; }
        /// <summary>ES: Jugada para animar (JSON de PlayScript).</summary>
        public string? PlayJson { get; set; }
    }

    public interface IExerciseBankService
    {
        Task<ResponseContract<List<BankExerciseDto>>> ListAsync(Guid userId, CancellationToken ct = default);
        Task<ResponseContract<BankExerciseDto>> CreateAsync(Guid userId, SaveBankExerciseDto dto, CancellationToken ct = default);
        Task<ResponseContract<BankExerciseDto>> UpdateAsync(Guid userId, bool isAdmin, Guid id, SaveBankExerciseDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteAsync(Guid userId, bool isAdmin, Guid id, CancellationToken ct = default);

        // ── Bloques propios del entrenador y mover ejercicios entre bloques ──
        Task<ResponseContract<List<BankBlockDto>>> BlocksAsync(Guid userId, CancellationToken ct = default);
        Task<ResponseContract<BankBlockDto>> CreateBlockAsync(Guid userId, SaveBankBlockDto dto, CancellationToken ct = default);
        Task<ResponseContract<BankBlockDto>> RenameBlockAsync(Guid userId, Guid blockId, SaveBankBlockDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteBlockAsync(Guid userId, Guid blockId, CancellationToken ct = default);
        Task<ResponseContract<BankExerciseDto>> MoveAsync(Guid userId, bool isAdmin, Guid id, MoveBankExerciseDto dto, CancellationToken ct = default);

        // ── Back office: ejercicios base del Modelo COA ──
        Task<ResponseContract<List<BankExerciseDto>>> ListBaseAsync(CancellationToken ct = default);
        Task<ResponseContract<BankExerciseDto>> SaveBaseAsync(Guid adminId, string componentKey, string code, SaveBankExerciseDto dto, CancellationToken ct = default);
        Task<ResponseContract<BankExerciseDto>> ResetBaseAsync(string componentKey, string code, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Banco de ejercicios: los del Modelo COA (los del planificador, con el nombre vigente del
    /// catálogo técnico) más los que crean los entrenadores, visibles solo para su autor, para los
    /// entrenadores de un equipo o para todos.
    /// </summary>
    public sealed partial class ExerciseBankService(
        ApplicationDbContext context,
        ITechnicalCatalogService catalog,
        ILogger<ExerciseBankService> logger) : IExerciseBankService
    {
        public static readonly string[] Methods = { "coa", "brasil", "espana", "propio", "otro" };
        public static readonly string[] Levels = { "basico", "intermedio", "avanzado" };
        public static readonly string[] CategoryKeys = { "BC1", "BC2", "BC3", "BC4" };

        /// <summary>ES: Objetivo de los ejercicios base según su componente.</summary>
        private static readonly Dictionary<string, string> BaseObjectives = new()
        {
            [MicroTemplateCatalog.Propulsion] = "Mecánica del lanzamiento: ritmo, trayectoria, dirección y fuerza.",
            [MicroTemplateCatalog.Saremas] = "Dominar cada tipo de lanzamiento técnico (SAREMAS+) en situación aislada.",
            [MicroTemplateCatalog.TwoByOne] = "Encadenar dos lanzamientos distintos como en el juego real.",
            [MicroTemplateCatalog.Scenarios] = "Decidir y ejecutar en situaciones de partido con presión.",
        };

        private static string Norm(string? v) => (v ?? "").Trim().ToLowerInvariant()
            .Replace("á", "a").Replace("é", "e").Replace("í", "i").Replace("ó", "o").Replace("ú", "u").Replace("ñ", "n");

        private static List<string> SplitCsv(string? v) =>
            string.IsNullOrWhiteSpace(v) ? new() : v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

        /// <summary>ES: Equipos en los que el usuario es entrenador (dueño o staff).</summary>
        private async Task<List<Guid>> CoachTeamsAsync(Guid userId, CancellationToken ct)
        {
            var staff = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == userId && tu.Status).Select(tu => tu.TeamId).ToListAsync(ct);
            return await context.Teams.AsNoTracking()
                .Where(t => t.Status != false && (t.CoachId == userId || staff.Contains(t.TeamId)))
                .Select(t => t.TeamId).ToListAsync(ct);
        }

        // ══════════════════════════════════════════════════════════════
        // LISTA
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<List<BankExerciseDto>>> ListAsync(Guid userId, CancellationToken ct = default)
        {
            try
            {
                var names = await catalog.GetNamesAsync(ct);
                var result = BaseExercises(names, await BaseRowsAsync(ct));

                var teams = await CoachTeamsAsync(userId, ct);
                var rows = await context.BankExercises.AsNoTracking()
                    .Where(e => e.DeletedAt == null && e.BaseKey == null &&
                                (e.OwnerId == userId || e.Visibility == BankExercise.Public ||
                                 (e.Visibility == BankExercise.TeamOnly && e.TeamId != null && teams.Contains(e.TeamId.Value))))
                    .OrderBy(e => e.Name)
                    .ToListAsync(ct);
                result.AddRange(await MapAsync(rows, userId, names, ct));
                return ResponseContract<List<BankExerciseDto>>.Ok(result, "Banco de ejercicios");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al leer el banco de ejercicios");
                return ResponseContract<List<BankExerciseDto>>.Fail("No se pudo cargar el banco de ejercicios.");
            }
        }

        public static string BaseKeyOf(string componentKey, string code) => $"{componentKey}:{code}";

        /// <summary>ES: Versiones editadas de los ejercicios base, por BaseKey.</summary>
        private async Task<Dictionary<string, BankExercise>> BaseRowsAsync(CancellationToken ct)
        {
            var rows = await context.BankExercises.AsNoTracking()
                .Where(e => e.DeletedAt == null && e.BaseKey != null)
                .ToListAsync(ct);
            return rows.GroupBy(r => r.BaseKey!, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.UpdatedAt).First(), StringComparer.Ordinal);
        }

        /// <summary>
        /// ES: Jugadas de los ejercicios base editados: (componente, código) → JSON. Las tandas de una
        /// sesión sin jugada propia muestran esta.
        /// </summary>
        public static async Task<Dictionary<(string Key, string Code), string>> BasePlaysAsync(
            ApplicationDbContext context, CancellationToken ct)
        {
            var rows = await context.BankExercises.AsNoTracking()
                .Where(e => e.DeletedAt == null && e.BaseKey != null && e.PlayJson != null)
                .Select(e => new { e.ComponentKey, e.Code, e.PlayJson, e.UpdatedAt })
                .ToListAsync(ct);
            return rows.GroupBy(r => (r.ComponentKey, r.Code))
                .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.UpdatedAt).First().PlayJson!);
        }

        /// <summary>
        /// ES: Ejercicios del Modelo COA (los del planificador), con su nombre vigente y lo que el
        /// administrador cambió en el back office.
        /// </summary>
        public static List<BankExerciseDto> BaseExercises(TechnicalNames names, IReadOnlyDictionary<string, BankExercise>? edited = null)
        {
            var template = MicroTemplateCatalog.Default("ordinario");
            var list = new List<BankExerciseDto>();
            foreach (var c in template.Components)
            {
                foreach (var s in c.Sections)
                {
                    list.Add(new BankExerciseDto
                    {
                        Id = $"coa:{c.Key}:{s.Code}",
                        ComponentKey = c.Key,
                        ComponentName = names.Component(c.Key),
                        Code = s.Code,
                        Name = names.Section(c.Key, s.Code, s.Name),
                        Objective = BaseObjectives.GetValueOrDefault(c.Key),
                        Method = "coa",
                        Level = "intermedio",
                        Visibility = BankExercise.Public,
                        Author = "Modelo COA",
                        IsBase = true,
                    });
                    if (edited != null && edited.TryGetValue(BaseKeyOf(c.Key, s.Code), out var row))
                        WithEdits(list[^1], row);
                }
            }
            return list;
        }

        /// <summary>ES: Copia al ejercicio base lo que cambió el administrador (no el id, el código ni el nombre).</summary>
        private static BankExerciseDto WithEdits(BankExerciseDto d, BankExercise r)
        {
            d.Objective = r.Objective ?? d.Objective;
            d.Description = r.Description;
            d.Modalities = SplitCsv(r.Modalities);
            d.Categories = SplitCsv(r.Categories);
            d.Level = r.Level;
            d.DefaultThrows = r.DefaultThrows;
            d.ThrowsPerSet = r.ThrowsPerSet;
            d.GoalMode = r.GoalMode;
            d.MinHitsPerSet = r.MinHitsPerSet;
            d.TargetHits = r.TargetHits;
            d.Modality = r.Modality;
            d.Box = r.Box;
            d.Distance = r.Distance;
            d.Meters = r.Meters;
            d.JackX = r.JackX;
            d.JackY = r.JackY;
            d.PlayJson = r.PlayJson;
            d.UpdatedAt = r.UpdatedAt;
            d.IsCustomized = true;
            return d;
        }

        private async Task<List<BankExerciseDto>> MapAsync(List<BankExercise> rows, Guid userId, TechnicalNames names, CancellationToken ct)
        {
            if (rows.Count == 0) return new();
            var owners = rows.Select(r => r.OwnerId).Distinct().ToList();
            var users = await context.Users.AsNoTracking().Where(u => owners.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName })
                .ToDictionaryAsync(u => u.UserId, u => $"{u.FirstName} {u.LastName}".Trim(), ct);
            var teamIds = rows.Where(r => r.TeamId != null).Select(r => r.TeamId!.Value).Distinct().ToList();
            var teams = await context.Teams.AsNoTracking().Where(t => teamIds.Contains(t.TeamId))
                .Select(t => new { t.TeamId, t.NameTeam }).ToDictionaryAsync(t => t.TeamId, t => t.NameTeam, ct);
            var blockNames = await BlockNamesAsync(rows.Select(r => r.ComponentKey), ct);
            return rows.Select(r =>
            {
                var dto = Map(r, userId, names,
                    users.GetValueOrDefault(r.OwnerId, "Entrenador"),
                    r.TeamId is { } t ? teams.GetValueOrDefault(t) : null);
                if (blockNames.TryGetValue(r.ComponentKey, out var block)) dto.ComponentName = block;
                return dto;
            }).ToList();
        }

        private static BankExerciseDto Map(BankExercise r, Guid userId, TechnicalNames names, string author, string? teamName) => new()
        {
            Id = r.BankExerciseId.ToString(),
            ComponentKey = r.ComponentKey,
            ComponentName = names.Component(r.ComponentKey),
            Code = r.Code,
            Name = r.Name,
            Objective = r.Objective,
            Description = r.Description,
            Method = r.Method,
            Modalities = SplitCsv(r.Modalities),
            Categories = SplitCsv(r.Categories),
            Level = r.Level,
            DefaultThrows = r.DefaultThrows,
            ThrowsPerSet = r.ThrowsPerSet,
            GoalMode = r.GoalMode,
            MinHitsPerSet = r.MinHitsPerSet,
            TargetHits = r.TargetHits,
            Modality = r.Modality,
            Box = r.Box,
            Distance = r.Distance,
            Meters = r.Meters,
            JackX = r.JackX,
            JackY = r.JackY,
            Visibility = r.Visibility,
            TeamId = r.TeamId,
            TeamName = teamName,
            PlayJson = r.PlayJson,
            Author = r.OwnerId == userId ? "Yo" : author,
            IsMine = r.OwnerId == userId,
            UpdatedAt = r.UpdatedAt,
        };

        // ══════════════════════════════════════════════════════════════
        // CREAR / EDITAR / BORRAR
        // ══════════════════════════════════════════════════════════════

        /// <summary>ES: "Escalera de distancias" → "ED".</summary>
        public static string CodeFromName(string name)
        {
            var words = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var code = string.Concat(words.Take(3).Select(w => char.ToUpperInvariant(w[0])));
            return code.Length == 0 ? "EJ" : code;
        }

        /// <summary>ES: Valida y copia los datos al ejercicio. Devuelve el error o null.</summary>
        public static string? Apply(BankExercise e, SaveBankExerciseDto dto, IReadOnlyCollection<Guid> myTeams,
            IReadOnlyCollection<string>? myBlocks = null)
        {
            var component = Norm(dto.ComponentKey);
            if (!MicroTemplateCatalog.ComponentKeys.Contains(component) && myBlocks?.Contains(component) != true)
                return "Elige un bloque: Propulsión, SAREMAS+, 2x1, Escenarios o uno de tus bloques.";
            var name = (dto.Name ?? "").Trim();
            if (name.Length == 0) return "Escribe el nombre del ejercicio.";
            if (name.Length > 80) return "El nombre no puede superar 80 caracteres.";
            var code = string.IsNullOrWhiteSpace(dto.Code) ? CodeFromName(name) : dto.Code.Trim();
            if (code.Length > 10) return "El código no puede superar 10 caracteres.";
            if (dto.Objective?.Length > 500) return "El objetivo no puede superar 500 caracteres.";
            if (dto.Description?.Length > 2000) return "La descripción no puede superar 2000 caracteres.";

            var method = string.IsNullOrWhiteSpace(dto.Method) ? "propio" : Norm(dto.Method);
            if (!Methods.Contains(method)) return "El método debe ser COA, Brasil, España, propio u otro.";
            var level = string.IsNullOrWhiteSpace(dto.Level) ? "intermedio" : Norm(dto.Level);
            if (!Levels.Contains(level)) return "El nivel debe ser básico, intermedio o avanzado.";

            var modalities = (dto.Modalities ?? new()).Select(Norm).Where(m => m.Length > 0).Distinct().ToList();
            if (modalities.Any(m => !SectionSetup.Modalities.Contains(m)))
                return "Las modalidades deben ser individual, pares o equipos.";
            var categories = (dto.Categories ?? new()).Select(c => c.Trim().ToUpperInvariant()).Where(c => c.Length > 0).Distinct().ToList();
            if (categories.Any(c => !CategoryKeys.Contains(c)))
                return "Las categorías deben ser BC1, BC2, BC3 o BC4.";

            if (dto.DefaultThrows is < 1 or > 500) return "Los lanzamientos por defecto deben estar entre 1 y 500.";
            if (dto.ThrowsPerSet is < 0 or > 100) return "Los lanzamientos por tanda deben estar entre 0 y 100.";
            var goal = string.IsNullOrWhiteSpace(dto.GoalMode) ? null : Norm(dto.GoalMode);
            if (goal != null && goal is not ("volumen" or "aciertos")) return "La meta debe ser volumen o aciertos.";
            if (dto.MinHitsPerSet is < 0) return "Los aciertos mínimos no pueden ser negativos.";
            if (goal == "aciertos" && dto.TargetHits is not > 0) return "Indica cuántos aciertos se piden.";
            if (goal == "aciertos" && dto.DefaultThrows is { } top && dto.TargetHits > top)
                return "Los aciertos pedidos no pueden ser más que los lanzamientos.";

            var (setup, setupError) = SectionSetup.Validate(dto.Modality, dto.Box, null, dto.Distance, null, dto.Meters, dto.JackX, dto.JackY);
            if (setupError != null) return setupError;

            var visibility = string.IsNullOrWhiteSpace(dto.Visibility) ? BankExercise.Private : Norm(dto.Visibility);
            if (!BankExercise.Visibilities.Contains(visibility)) return "La visibilidad debe ser privado, equipo o publico.";
            Guid? teamId = null;
            if (visibility == BankExercise.TeamOnly)
            {
                teamId = dto.TeamId ?? (myTeams.Count == 1 ? myTeams.First() : null);
                if (teamId is null) return "Elige el equipo con el que lo compartes.";
                if (!myTeams.Contains(teamId.Value)) return "Solo puedes compartirlo con un equipo que entrenas.";
            }

            e.ComponentKey = component;
            e.Code = code;
            e.Name = name;
            e.Objective = string.IsNullOrWhiteSpace(dto.Objective) ? null : dto.Objective.Trim();
            e.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
            e.Method = method;
            e.Modalities = modalities.Count == 0 ? null : string.Join(",", modalities);
            e.Categories = categories.Count == 0 ? null : string.Join(",", categories);
            e.Level = level;
            e.DefaultThrows = dto.DefaultThrows;
            e.ThrowsPerSet = dto.ThrowsPerSet;
            e.GoalMode = goal;
            e.MinHitsPerSet = goal == "aciertos" ? null : dto.MinHitsPerSet;
            e.TargetHits = goal == "aciertos" ? dto.TargetHits : null;
            e.Modality = setup.Modality;
            e.Box = setup.Box;
            e.Distance = setup.Distance;
            e.Meters = setup.Meters;
            e.JackX = setup.JackX;
            e.JackY = setup.JackY;
            var (playJson, playError) = PlayScript.Clean(dto.PlayJson);
            if (playError != null) return playError;
            e.PlayJson = playJson;
            e.Visibility = visibility;
            e.TeamId = teamId;
            e.UpdatedAt = DateTime.Now;
            return null;
        }

        public async Task<ResponseContract<BankExerciseDto>> CreateAsync(Guid userId, SaveBankExerciseDto dto, CancellationToken ct = default)
        {
            try
            {
                var e = new BankExercise { OwnerId = userId, CreatedAt = DateTime.Now };
                var error = Apply(e, dto, await CoachTeamsAsync(userId, ct), await BlockKeysAsync(userId, ct));
                if (error != null) return ResponseContract<BankExerciseDto>.Invalid(error);
                context.BankExercises.Add(e);
                await context.SaveChangesAsync(ct);
                return ResponseContract<BankExerciseDto>.Ok(
                    (await MapAsync(new List<BankExercise> { e }, userId, await catalog.GetNamesAsync(ct), ct)).First(),
                    "Ejercicio guardado en el banco");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error al crear un ejercicio del banco");
                return ResponseContract<BankExerciseDto>.Fail("No se pudo guardar el ejercicio.");
            }
        }

        public async Task<ResponseContract<BankExerciseDto>> UpdateAsync(
            Guid userId, bool isAdmin, Guid id, SaveBankExerciseDto dto, CancellationToken ct = default)
        {
            try
            {
                var e = await context.BankExercises.FirstOrDefaultAsync(x => x.BankExerciseId == id && x.DeletedAt == null && x.BaseKey == null, ct);
                if (e is null) return ResponseContract<BankExerciseDto>.NotFound("El ejercicio no existe.");
                if (e.OwnerId != userId && !isAdmin)
                    return ResponseContract<BankExerciseDto>.Forbidden("Solo quien creó el ejercicio puede editarlo.");
                var error = Apply(e, dto, await CoachTeamsAsync(e.OwnerId, ct), await BlockKeysAsync(e.OwnerId, ct));
                if (error != null) return ResponseContract<BankExerciseDto>.Invalid(error);
                await context.SaveChangesAsync(ct);
                return ResponseContract<BankExerciseDto>.Ok(
                    (await MapAsync(new List<BankExercise> { e }, userId, await catalog.GetNamesAsync(ct), ct)).First(),
                    "Ejercicio actualizado");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error al editar el ejercicio {Id}", id);
                return ResponseContract<BankExerciseDto>.Fail("No se pudo guardar el ejercicio.");
            }
        }

        public async Task<ResponseContract<bool>> DeleteAsync(Guid userId, bool isAdmin, Guid id, CancellationToken ct = default)
        {
            try
            {
                var e = await context.BankExercises.FirstOrDefaultAsync(x => x.BankExerciseId == id && x.DeletedAt == null && x.BaseKey == null, ct);
                if (e is null) return ResponseContract<bool>.NotFound("El ejercicio no existe.");
                if (e.OwnerId != userId && !isAdmin)
                    return ResponseContract<bool>.Forbidden("Solo quien creó el ejercicio puede borrarlo.");
                // Se oculta: las sesiones que ya lo usan guardan su propia copia.
                e.DeletedAt = DateTime.Now;
                await context.SaveChangesAsync(ct);
                return ResponseContract<bool>.Ok(true, "Ejercicio eliminado del banco");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error al borrar el ejercicio {Id}", id);
                return ResponseContract<bool>.Fail("No se pudo borrar el ejercicio.");
            }
        }

        // ══════════════════════════════════════════════════════════════
        // BACK OFFICE: EJERCICIOS BASE DEL MODELO COA
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<List<BankExerciseDto>>> ListBaseAsync(CancellationToken ct = default)
        {
            try
            {
                var list = BaseExercises(await catalog.GetNamesAsync(ct), await BaseRowsAsync(ct));
                return ResponseContract<List<BankExerciseDto>>.Ok(list, "Ejercicios del Modelo COA");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al leer los ejercicios base del Modelo COA");
                return ResponseContract<List<BankExerciseDto>>.Fail("No se pudieron cargar los ejercicios del Modelo COA.");
            }
        }

        /// <summary>
        /// ES: Guarda la versión editada de un ejercicio base. La ven todos los entrenadores en el
        /// banco y los atletas en las tandas de ese ejercicio que no tengan jugada propia.
        /// </summary>
        public async Task<ResponseContract<BankExerciseDto>> SaveBaseAsync(
            Guid adminId, string componentKey, string code, SaveBankExerciseDto dto, CancellationToken ct = default)
        {
            try
            {
                var names = await catalog.GetNamesAsync(ct);
                var key = Norm(componentKey);
                var baseItem = BaseExercises(names).FirstOrDefault(b => b.ComponentKey == key && b.Code == (code ?? "").Trim());
                if (baseItem is null) return ResponseContract<BankExerciseDto>.NotFound("El ejercicio del Modelo COA no existe.");
                var baseKey = BaseKeyOf(baseItem.ComponentKey, baseItem.Code);

                var row = await context.BankExercises
                    .Where(e => e.DeletedAt == null && e.BaseKey == baseKey)
                    .OrderByDescending(e => e.UpdatedAt)
                    .FirstOrDefaultAsync(ct);
                var isNew = row is null;
                row ??= new BankExercise { OwnerId = adminId, BaseKey = baseKey, CreatedAt = DateTime.Now };

                // El componente, el código y el nombre son los del catálogo técnico; es público y del método COA.
                dto.ComponentKey = baseItem.ComponentKey;
                dto.Code = baseItem.Code;
                dto.Name = baseItem.Name;
                dto.Method = "coa";
                dto.Visibility = BankExercise.Public;
                dto.TeamId = null;
                var error = Apply(row, dto, Array.Empty<Guid>());
                if (error != null) return ResponseContract<BankExerciseDto>.Invalid(error);
                row.BaseKey = baseKey;
                if (isNew) context.BankExercises.Add(row);
                await context.SaveChangesAsync(ct);
                return ResponseContract<BankExerciseDto>.Ok(WithEdits(baseItem, row), "Ejercicio del Modelo COA actualizado para todos");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error al guardar el ejercicio base {Component}:{Code}", componentKey, code);
                return ResponseContract<BankExerciseDto>.Fail("No se pudo guardar el ejercicio.");
            }
        }

        /// <summary>ES: Vuelve un ejercicio base a su versión original. Las sesiones ya creadas no cambian.</summary>
        public async Task<ResponseContract<BankExerciseDto>> ResetBaseAsync(string componentKey, string code, CancellationToken ct = default)
        {
            try
            {
                var names = await catalog.GetNamesAsync(ct);
                var key = Norm(componentKey);
                var baseItem = BaseExercises(names).FirstOrDefault(b => b.ComponentKey == key && b.Code == (code ?? "").Trim());
                if (baseItem is null) return ResponseContract<BankExerciseDto>.NotFound("El ejercicio del Modelo COA no existe.");
                var baseKey = BaseKeyOf(baseItem.ComponentKey, baseItem.Code);
                var rows = await context.BankExercises.Where(e => e.DeletedAt == null && e.BaseKey == baseKey).ToListAsync(ct);
                foreach (var r in rows) r.DeletedAt = DateTime.Now;
                await context.SaveChangesAsync(ct);
                return ResponseContract<BankExerciseDto>.Ok(baseItem, "Ejercicio restaurado a la versión original");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error al restaurar el ejercicio base {Component}:{Code}", componentKey, code);
                return ResponseContract<BankExerciseDto>.Fail("No se pudo restaurar el ejercicio.");
            }
        }
    }
}
