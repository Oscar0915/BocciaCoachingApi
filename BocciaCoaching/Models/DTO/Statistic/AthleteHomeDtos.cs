namespace BocciaCoaching.Models.DTO.Statistic
{
    /// <summary>ES: "Mi resumen" del atleta para su pantalla de inicio.</summary>
    public class AthleteHomeSummaryDto
    {
        public DateTime Today { get; set; }
        public List<AthleteHomeSessionDto> TodaySessions { get; set; } = new();
        public List<AthleteHomeDayDto> Week { get; set; } = new();
        public double? WeekLoad { get; set; }
        public double? WeekRpe { get; set; }
        public double? WeekPlannedRpe { get; set; }
        public int MonthDone { get; set; }
        public int MonthDue { get; set; }
        public double? MonthCompliance { get; set; }
        public List<AthleteHomeWellnessDto> Wellness { get; set; } = new();
        public double? WellnessAverage { get; set; }
        public List<AthleteHomeTestDto> Tests { get; set; } = new();
        public AthleteHomeEventDto? NextEvent { get; set; }
    }

    public class AthleteHomeSessionDto
    {
        public Guid TrainingSessionId { get; set; }
        public string? MacrocycleName { get; set; }
        public int MicrocycleNumber { get; set; }
        public string? MicrocycleType { get; set; }
        public string? PeriodName { get; set; }
        public int Duration { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? ScheduledTime { get; set; }
        public int Parts { get; set; }
        public int Throws { get; set; }
    }

    public class AthleteHomeDayDto
    {
        public DateTime Date { get; set; }
        /// <summary>ES: done | missed | pending | rest (sin sesión) | partial (hizo algunas).</summary>
        public string Status { get; set; } = "rest";
        public int Sessions { get; set; }
        public int Done { get; set; }
    }

    public class AthleteHomeWellnessDto
    {
        public DateTime Date { get; set; }
        public double Score { get; set; }
        /// <summary>ES: Green | Yellow | Red.</summary>
        public string? Level { get; set; }
        /// <summary>ES: Dimensiones del cuestionario de McLean, 1 a 5 (más alto, mejor).</summary>
        public int Sleep { get; set; }
        public int Fatigue { get; set; }
        public int MusclePain { get; set; }
        public int Stress { get; set; }
        public int Mood { get; set; }
    }

    public class AthleteHomeTestDto
    {
        /// <summary>ES: fuerza | direccion | saremas.</summary>
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public double? Last { get; set; }
        public double? Previous { get; set; }
        public DateTime? LastDate { get; set; }
        public List<AthleteHomePointDto> Points { get; set; } = new();
    }

    public class AthleteHomePointDto
    {
        public DateTime Date { get; set; }
        public double Value { get; set; }
    }

    public class AthleteHomeEventDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Type { get; set; }
        public DateTime StartDate { get; set; }
        public string? Location { get; set; }
        public int DaysLeft { get; set; }
    }
}
