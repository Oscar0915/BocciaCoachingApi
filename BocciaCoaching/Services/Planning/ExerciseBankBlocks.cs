using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Bloque de entrenamiento propio de un entrenador en su banco de ejercicios (además de
    /// Propulsión, SAREMAS+, 2x1 y Escenarios). Solo lo ve quien lo crea; en el planificador se
    /// convierte en un bloque de la sesión con su nombre.
    /// </summary>
    [Table("BankBlock")]
    public class BankBlock
    {
        [Key]
        public Guid BankBlockId { get; set; } = Guid.NewGuid();

        public Guid OwnerId { get; set; }

        /// <summary>ES: Clave del bloque en los ejercicios ("blk-xxxxxxxx").</summary>
        [MaxLength(20)]
        public string Key { get; set; } = string.Empty;

        [MaxLength(40)]
        public string Name { get; set; } = string.Empty;

        public int Order { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}

namespace BocciaCoaching.Services.Planning
{
    public sealed class BankBlockDto
    {
        /// <summary>ES: Null en los bloques del Modelo COA.</summary>
        public Guid? Id { get; set; }
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsCustom { get; set; }
        public int Exercises { get; set; }
    }

    public sealed class SaveBankBlockDto
    {
        public string Name { get; set; } = string.Empty;
    }

    public sealed class MoveBankExerciseDto
    {
        public string ComponentKey { get; set; } = string.Empty;
    }

    public sealed partial class ExerciseBankService
    {
        public const int MaxBlocks = 20;
        public const string BlockPrefix = "blk-";

        private Task<List<string>> BlockKeysAsync(Guid ownerId, CancellationToken ct) =>
            context.BankBlocks.AsNoTracking().Where(b => b.OwnerId == ownerId).Select(b => b.Key).ToListAsync(ct);

        /// <summary>ES: Nombre de los bloques propios que aparecen en los ejercicios (de cualquier autor).</summary>
        private async Task<Dictionary<string, string>> BlockNamesAsync(IEnumerable<string> keys, CancellationToken ct)
        {
            var custom = keys.Where(k => k.StartsWith(BlockPrefix, StringComparison.Ordinal)).Distinct().ToList();
            if (custom.Count == 0) return new();
            return await context.BankBlocks.AsNoTracking()
                .Where(b => custom.Contains(b.Key))
                .ToDictionaryAsync(b => b.Key, b => b.Name, ct);
        }

        /// <summary>ES: Nombre limpio del bloque o el error.</summary>
        public static (string? Name, string? Error) CleanBlockName(string? name)
        {
            var n = string.Join(' ', (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));
            if (n.Length < 2) return (null, "Escribe el nombre del bloque.");
            if (n.Length > 40) return (null, "El nombre del bloque admite máximo 40 caracteres.");
            return (n, null);
        }

        public async Task<ResponseContract<List<BankBlockDto>>> BlocksAsync(Guid userId, CancellationToken ct = default)
        {
            var names = await catalog.GetNamesAsync(ct);
            var mine = await context.BankBlocks.AsNoTracking().Where(b => b.OwnerId == userId)
                .OrderBy(b => b.Order).ThenBy(b => b.CreatedAt).ToListAsync(ct);
            var keys = mine.Select(b => b.Key).ToList();
            var counts = await context.BankExercises.AsNoTracking()
                .Where(e => e.OwnerId == userId && e.DeletedAt == null && e.BaseKey == null && keys.Contains(e.ComponentKey))
                .GroupBy(e => e.ComponentKey)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.Key, g => g.Count, ct);
            var result = MicroTemplateCatalog.ComponentKeys
                .Select(k => new BankBlockDto { Key = k, Name = names.Component(k) })
                .Concat(mine.Select(b => new BankBlockDto
                {
                    Id = b.BankBlockId,
                    Key = b.Key,
                    Name = b.Name,
                    IsCustom = true,
                    Exercises = counts.GetValueOrDefault(b.Key),
                }))
                .ToList();
            return ResponseContract<List<BankBlockDto>>.Ok(result);
        }

        public async Task<ResponseContract<BankBlockDto>> CreateBlockAsync(Guid userId, SaveBankBlockDto dto, CancellationToken ct = default)
        {
            var (name, error) = CleanBlockName(dto.Name);
            if (error != null) return ResponseContract<BankBlockDto>.Invalid(error);
            var mine = await context.BankBlocks.Where(b => b.OwnerId == userId).ToListAsync(ct);
            if (mine.Count >= MaxBlocks) return ResponseContract<BankBlockDto>.Invalid($"Puedes tener máximo {MaxBlocks} bloques propios.");
            var names = await catalog.GetNamesAsync(ct);
            var taken = mine.Select(b => b.Name)
                .Concat(MicroTemplateCatalog.ComponentKeys.Select(names.Component))
                .Concat(MicroTemplateCatalog.ComponentNames.Values);
            if (taken.Any(t => string.Equals(t, name, StringComparison.OrdinalIgnoreCase)))
                return ResponseContract<BankBlockDto>.Invalid("Ya tienes un bloque con ese nombre.");

            var block = new BankBlock
            {
                OwnerId = userId,
                Key = BlockPrefix + Guid.NewGuid().ToString("N")[..8],
                Name = name!,
                Order = mine.Count == 0 ? 1 : mine.Max(b => b.Order) + 1,
                CreatedAt = DateTime.Now,
            };
            context.BankBlocks.Add(block);
            await context.SaveChangesAsync(ct);
            return ResponseContract<BankBlockDto>.Ok(
                new BankBlockDto { Id = block.BankBlockId, Key = block.Key, Name = block.Name, IsCustom = true }, "Bloque creado");
        }

        public async Task<ResponseContract<BankBlockDto>> RenameBlockAsync(Guid userId, Guid blockId, SaveBankBlockDto dto, CancellationToken ct = default)
        {
            var (name, error) = CleanBlockName(dto.Name);
            if (error != null) return ResponseContract<BankBlockDto>.Invalid(error);
            var block = await context.BankBlocks.FirstOrDefaultAsync(b => b.BankBlockId == blockId && b.OwnerId == userId, ct);
            if (block == null) return ResponseContract<BankBlockDto>.NotFound("El bloque no existe.");
            if (await context.BankBlocks.AnyAsync(b => b.OwnerId == userId && b.BankBlockId != blockId && b.Name == name, ct))
                return ResponseContract<BankBlockDto>.Invalid("Ya tienes un bloque con ese nombre.");
            block.Name = name!;
            await context.SaveChangesAsync(ct);
            return ResponseContract<BankBlockDto>.Ok(
                new BankBlockDto { Id = block.BankBlockId, Key = block.Key, Name = block.Name, IsCustom = true }, "Bloque renombrado");
        }

        public async Task<ResponseContract<bool>> DeleteBlockAsync(Guid userId, Guid blockId, CancellationToken ct = default)
        {
            var block = await context.BankBlocks.FirstOrDefaultAsync(b => b.BankBlockId == blockId && b.OwnerId == userId, ct);
            if (block == null) return ResponseContract<bool>.NotFound("El bloque no existe.");
            var inUse = await context.BankExercises.CountAsync(e => e.ComponentKey == block.Key && e.DeletedAt == null, ct);
            if (inUse > 0)
                return ResponseContract<bool>.Invalid(
                    $"El bloque tiene {inUse} {(inUse == 1 ? "ejercicio" : "ejercicios")}: muévelos a otro bloque antes de borrarlo.");
            context.BankBlocks.Remove(block);
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, "Bloque eliminado");
        }

        /// <summary>ES: Cambia un ejercicio propio de bloque (arrastrar en el tablero).</summary>
        public async Task<ResponseContract<BankExerciseDto>> MoveAsync(Guid userId, bool isAdmin, Guid id, MoveBankExerciseDto dto, CancellationToken ct = default)
        {
            var e = await context.BankExercises.FirstOrDefaultAsync(x => x.BankExerciseId == id && x.DeletedAt == null && x.BaseKey == null, ct);
            if (e is null) return ResponseContract<BankExerciseDto>.NotFound("El ejercicio no existe.");
            if (e.OwnerId != userId && !isAdmin)
                return ResponseContract<BankExerciseDto>.Forbidden("Solo quien creó el ejercicio puede cambiarlo de bloque.");
            var key = (dto.ComponentKey ?? string.Empty).Trim().ToLowerInvariant();
            if (!MicroTemplateCatalog.ComponentKeys.Contains(key) && !(await BlockKeysAsync(e.OwnerId, ct)).Contains(key))
                return ResponseContract<BankExerciseDto>.Invalid("Ese bloque no existe en tu banco.");
            if (e.ComponentKey != key)
            {
                e.ComponentKey = key;
                e.UpdatedAt = DateTime.Now;
                await context.SaveChangesAsync(ct);
            }
            return ResponseContract<BankExerciseDto>.Ok(
                (await MapAsync(new List<BankExercise> { e }, userId, await catalog.GetNamesAsync(ct), ct)).First(), "Ejercicio movido");
        }
    }
}
