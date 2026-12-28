namespace BocciaCoaching.Models.DTO.AssessSaremas
{
    public class RequestAddSaremasDetailDto
    {
        public int ThrowNumber { get; set; }
        public string Diagonal { get; set; } = string.Empty;
        public string TechnicalComponent { get; set; } = string.Empty;
        public int ScoreObtained { get; set; }

        /// <summary>ES: Puntaje exacto (0-5 con decimales). Si viene, <see cref="ScoreObtained"/> se calcula de él.</summary>
        public double? ScoreValue { get; set; }
        public string? Observations { get; set; }
        public string? FailureTags { get; set; }
        /// <summary>
        /// ES: Lanzamiento activo. Las versiones instaladas de la app lo envían como texto
        /// ("Activo", "Active", "Ativo"), por eso se lee con <see cref="ActiveFlagJsonConverter"/>.
        /// </summary>
        [System.Text.Json.Serialization.JsonConverter(typeof(BocciaCoaching.Utils.ActiveFlagJsonConverter))]
        public bool Status { get; set; } = true;
        public Guid AthleteId { get; set; }
        public Guid SaremasEvalId { get; set; }

        /// <summary>ES: derecha | izquierda. Obligatoria si la evaluación es con ambas manos o se elige en cada lanzamiento.</summary>
        public string? Hand { get; set; }


        // Datos de cancha (solo para "Salida")
        public double? WhiteBallX { get; set; }
        public double? WhiteBallY { get; set; }
        public double? ColorBallX { get; set; }
        public double? ColorBallY { get; set; }
        public double? EstimatedDistance { get; set; }
        public double? LaunchPointX { get; set; }
        public double? LaunchPointY { get; set; }
        public double? DistanceToLaunchPoint { get; set; }

        /// <summary>
        /// ES: Posición de la cancha (metros) marcada para el grupo de 6 lanzamientos al que pertenece
        /// este. Los penales no la usan (null).
        /// </summary>
        public double? PositionX { get; set; }
        public double? PositionY { get; set; }
    }
}

