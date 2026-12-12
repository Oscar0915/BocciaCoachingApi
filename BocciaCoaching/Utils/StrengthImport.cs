using BocciaCoaching.Models.DTO.AssessStrength;

namespace BocciaCoaching.Utils
{
    /// <summary>
    /// ES: Reglas para cargar evaluaciones de fuerza hechas a mano (planilla "CONTROL FUERZA").
    /// La planilla trae los 36 lanzamientos de la prueba estándar: cajón, distancia,
    /// calificación 0-5 y desviación lateral -5..5.
    /// </summary>
    public static class StrengthImport
    {
        public const string Source = "excel";
        public const int MaxDeviation = 5;
        public const int MaxBox = 18;

        /// <summary>ES: Devuelve el primer error encontrado o null si la carga es válida.</summary>
        public static string? Validate(ImportStrengthEvaluationDto dto, DateTime today)
        {
            if (dto.AthleteId == Guid.Empty) return "Selecciona el atleta.";
            if (dto.TeamId == Guid.Empty) return "Selecciona el equipo.";
            if (dto.EvaluationDate == default) return "Indica la fecha de la evaluación.";
            if (dto.EvaluationDate.Date > today.Date) return "La fecha de la evaluación no puede ser futura.";
            if (dto.EvaluationDate.Year < 2000) return "La fecha de la evaluación no es válida.";
            if (EvaluationHands.NormalizeHand(dto.Hand) == "?") return "La mano debe ser 'derecha' o 'izquierda'.";

            var throws = dto.Throws ?? new();
            if (throws.Count != StrengthStatsCalculator.TotalThrows)
                return $"La evaluación debe tener {StrengthStatsCalculator.TotalThrows} lanzamientos y trae {throws.Count}.";

            var orders = throws.Select(t => t.ThrowOrder).OrderBy(o => o).ToList();
            if (!orders.SequenceEqual(Enumerable.Range(1, StrengthStatsCalculator.TotalThrows)))
                return "Los lanzamientos deben estar numerados del 1 al 36 sin repetir.";

            foreach (var t in throws.OrderBy(t => t.ThrowOrder))
            {
                var n = t.ThrowOrder;
                if (t.BoxNumber < 1 || t.BoxNumber > MaxBox) return $"Lanzamiento {n}: el cajón debe estar entre 1 y {MaxBox}.";
                if (!StrengthStatsCalculator.IsShort(t.TargetDistance) && !StrengthStatsCalculator.IsMedium(t.TargetDistance)
                    && !StrengthStatsCalculator.IsLong(t.TargetDistance))
                    return $"Lanzamiento {n}: la distancia debe estar entre 1,5 y 10 m.";
                if (t.ScoreObtained < 0 || t.ScoreObtained > StrengthStatsCalculator.MaxScorePerThrow || t.ScoreObtained != decimal.Truncate(t.ScoreObtained))
                    return $"Lanzamiento {n}: la calificación debe ser un número entero de 0 a 5.";
                if (t.Deviation is { } d && (d < -MaxDeviation || d > MaxDeviation))
                    return $"Lanzamiento {n}: la desviación debe estar entre -5 y 5.";
            }
            return null;
        }

        /// <summary>ES: Misma prueba ya cargada: mismas calificaciones en el mismo orden.</summary>
        public static bool SameScores(IEnumerable<(int Order, decimal? Score)> existing, IEnumerable<ImportStrengthThrowDto> incoming)
        {
            var a = existing.OrderBy(t => t.Order).Select(t => t.Score ?? 0).ToList();
            var b = incoming.OrderBy(t => t.ThrowOrder).Select(t => t.ScoreObtained).ToList();
            return a.SequenceEqual(b);
        }

        public static string DefaultDescription(string? fileName)
        {
            var name = Path.GetFileNameWithoutExtension(fileName ?? string.Empty).Trim();
            if (name.Length > 60) name = name[..60];
            return string.IsNullOrEmpty(name) ? "Importada desde Excel" : $"Importada desde Excel ({name})";
        }
    }
}
