using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Subscriptions;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Maintenance
{
    public sealed class StatisticsMaintenanceResult
    {
        public bool AthletesTableCreated { get; set; }
        public int AthletesBackfilled { get; set; }
        public int StrengthUpdated { get; set; }
        public int StrengthCreated { get; set; }
        public int DirectionUpdated { get; set; }
        public int DirectionCreated { get; set; }
        public int DirectionDeviationsFilled { get; set; }
    }

    public interface IStatisticsMaintenanceService
    {
        Task<StatisticsMaintenanceResult> RunAsync(CancellationToken ct = default);

        /// <summary>ES: Solo crea tablas, columnas e índices que falten (rápido e idempotente).</summary>
        Task EnsureSchemaAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Pone al día la base de datos de las pruebas de fuerza y dirección. Es idempotente
    /// (se puede ejecutar cuantas veces se quiera):
    /// <list type="number">
    /// <item>Crea las tablas <c>AthletesToEvaluated</c>, <c>UserSignature</c> y <c>TicketAttachment</c> si no existen.</item>
    /// <item>Registra en <c>AthletesToEvaluated</c> a los atletas que ya tienen lanzamientos de fuerza.</item>
    /// <item>Marca la desviación (izquierda/derecha) de los lanzamientos de dirección que no la
    /// tienen, a partir de la coordenada X (vista del atleta; la zona del jack es centro).</item>
    /// <item>Recalcula todas las estadísticas guardadas a partir de los lanzamientos, en escala
    /// 0-100 (antes se guardaban como fracción 0-1).</item>
    /// <item>Crea las estadísticas que faltan para los atletas que completaron los 36 lanzamientos.</item>
    /// </list>
    /// </summary>
    public sealed class StatisticsMaintenanceService(
        ApplicationDbContext context,
        ILogger<StatisticsMaintenanceService> logger) : IStatisticsMaintenanceService
    {
        private static readonly string[] CancelledStates = ["C", "Cancelled"];

        public async Task<StatisticsMaintenanceResult> RunAsync(CancellationToken ct = default)
        {
            var result = new StatisticsMaintenanceResult();

            result.AthletesTableCreated = await EnsureTablesAsync(ct);
            result.AthletesBackfilled = await BackfillAthletesAsync(ct);
            result.DirectionDeviationsFilled = await FillDirectionDeviationsAsync(ct);
            await RecalculateStrengthAsync(result, ct);
            await RecalculateDirectionAsync(result, ct);
            await BackfillGeoAsync(ct);
            await FixRegistrationDataAsync(ct);
            await SplitLegacyNamesAsync(ct);
            await ForceChangeOfLegacyDefaultPasswordAsync(ct);

            logger.LogInformation(
                "Mantenimiento de estadísticas: tabla AthletesToEvaluated creada={Created}, atletas registrados={Athletes}, " +
                "desviaciones completadas={Dev}, fuerza actualizadas={SU} creadas={SC}, dirección actualizadas={DU} creadas={DC}",
                result.AthletesTableCreated, result.AthletesBackfilled, result.DirectionDeviationsFilled,
                result.StrengthUpdated, result.StrengthCreated, result.DirectionUpdated, result.DirectionCreated);
            return result;
        }

        public async Task EnsureSchemaAsync(CancellationToken ct = default) => await EnsureTablesAsync(ct);

        // ── Seguridad: contraseña por defecto antigua ─────────────────────

        /// <summary>
        /// ES: Antes, los atletas creados por su entrenador quedaban con la contraseña fija
        /// "boccia123". Una sola vez (marca en SecurityMigration) se obliga a esas cuentas a
        /// cambiarla en su próximo ingreso.
        /// </summary>
        private async Task ForceChangeOfLegacyDefaultPasswordAsync(CancellationToken ct)
        {
            const string marker = "force-change-boccia123";
            try
            {
                await context.Database.ExecuteSqlRawAsync("""
                    CREATE TABLE IF NOT EXISTS `SecurityMigration` (
                      `Name` varchar(80) NOT NULL,
                      `AppliedAt` datetime(6) NOT NULL,
                      PRIMARY KEY (`Name`)
                    ) CHARACTER SET=utf8mb4;
                    """, ct);
                var done = await context.Database
                    .SqlQueryRaw<int>("SELECT COUNT(*) AS `Value` FROM `SecurityMigration` WHERE `Name` = {0}", marker)
                    .SingleAsync(ct);
                if (done > 0) return;

                var athletes = await context.Users
                    .Where(u => !u.MustChangePassword && u.Password != null &&
                                u.UserRoles!.Any(r => r.RolId == RoleIds.Athlete))
                    .ToListAsync(ct);
                var flagged = 0;
                foreach (var u in athletes)
                {
                    bool matches;
                    try { matches = BCrypt.Net.BCrypt.Verify("boccia123", u.Password); }
                    catch (BCrypt.Net.SaltParseException) { matches = false; }
                    if (!matches) continue;
                    u.MustChangePassword = true;
                    flagged++;
                }
                await context.SaveChangesAsync(ct);
                await context.Database.ExecuteSqlRawAsync(
                    "INSERT INTO `SecurityMigration` (`Name`, `AppliedAt`) VALUES ({0}, UTC_TIMESTAMP(6))", [marker], ct);
                logger.LogWarning("Seguridad: {Count} cuentas con la contraseña por defecto deberán cambiarla", flagged);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "No se pudo revisar las contraseñas por defecto");
            }
        }

        // ── Tablas ────────────────────────────────────────────────────────

        private async Task<bool> TableExistsAsync(string table, CancellationToken ct)
        {
            var count = await context.Database
                .SqlQueryRaw<int>("SELECT COUNT(*) AS `Value` FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = {0}", table)
                .SingleAsync(ct);
            return count > 0;
        }

        /// <summary>
        /// ES: Un macro activo por atleta: si un atleta tiene varios sin archivar (de equipos distintos),
        /// queda activo el más reciente y los demás pasan al historial. Idempotente.
        /// </summary>
        private async Task ArchiveDuplicatedMacrosAsync(CancellationToken ct)
        {
            try
            {
                var archived = await context.Database.ExecuteSqlRawAsync("""
                    UPDATE `Macrocycle` m
                    JOIN (
                        SELECT `AthleteId`, MAX(`CreatedAt`) AS `Latest`
                        FROM `Macrocycle`
                        WHERE `ArchivedAt` IS NULL
                        GROUP BY `AthleteId`
                        HAVING COUNT(*) > 1
                    ) d ON d.`AthleteId` = m.`AthleteId`
                    SET m.`ArchivedAt` = UTC_TIMESTAMP(6)
                    WHERE m.`ArchivedAt` IS NULL AND m.`CreatedAt` < d.`Latest`
                    """, ct);
                if (archived > 0) logger.LogInformation("Macrocycle: {Count} macros archivados (un activo por atleta)", archived);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "No se pudieron archivar los macros duplicados");
            }
        }

        private async Task<bool> EnsureTablesAsync(CancellationToken ct)
        {
            var created = false;
            // Columnas que usan consultas frecuentes (resumen, usuarios del back office): primero, para que
            // un fallo más abajo no las deje sin crear.
            await EnsureColumnAsync("User", "DeletedAt", "datetime(6) NULL", ct);
            // Bloqueo temporal por intentos fallidos de inicio de sesión.
            await EnsureColumnAsync("User", "FailedLoginCount", "int NOT NULL DEFAULT 0", ct);
            await EnsureColumnAsync("User", "LockoutUntil", "datetime(6) NULL", ct);
            // Verificación de perfil: el resultado vive en el usuario (lo leen listas de equipo y notificaciones).
            await EnsureColumnAsync("User", "VerifiedAt", "datetime(6) NULL", ct);
            await EnsureColumnAsync("User", "VerifiedRole", "varchar(12) NULL", ct);
            await EnsureColumnAsync("User", "VerifiedSummary", "varchar(200) NULL", ct);
            // Registro: constancia de la aceptación de términos y tratamiento de datos (Ley 1581).
            await EnsureColumnAsync("User", "TermsAcceptedAt", "datetime(6) NULL", ct);
            // Macro único por atleta (los demás quedan archivados) y nivel de los equipos.
            await EnsureColumnAsync("Macrocycle", "ArchivedAt", "datetime(6) NULL", ct);
            await EnsureColumnAsync("Macrocycle", "PendingEditorId", "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);
            await EnsureColumnAsync("Macrocycle", "PendingEditorAt", "datetime(6) NULL", ct);
            await EnsureColumnAsync("Team", "Level", "varchar(12) NULL", ct);
            await ArchiveDuplicatedMacrosAsync(ct);
            if (!await TableExistsAsync("AthletesToEvaluated", ct))
            {
                await context.Database.ExecuteSqlRawAsync("""
                    CREATE TABLE IF NOT EXISTS `AthletesToEvaluated` (
                        `AthletesToEvaluatedId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                        `CoachId`               char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                        `AthleteId`             char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                        `AssessStrengthId`      char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                        PRIMARY KEY (`AthletesToEvaluatedId`),
                        INDEX `IX_AthletesToEvaluated_AssessStrengthId` (`AssessStrengthId`),
                        INDEX `IX_AthletesToEvaluated_AthleteId` (`AthleteId`),
                        INDEX `IX_AthletesToEvaluated_CoachId` (`CoachId`)
                    ) CHARACTER SET = utf8mb4;
                    """, ct);
                created = true;
                logger.LogWarning("Se creó la tabla AthletesToEvaluated, que no existía en la base de datos.");
            }

            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `UserSignature` (
                    `UserId`      char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `ContentType` varchar(20) NOT NULL,
                    `ImageBase64` longtext NOT NULL,
                    `UpdatedAt`   datetime(6) NOT NULL,
                    PRIMARY KEY (`UserId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);

            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `TicketAttachment` (
                    `AttachmentId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `TicketId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `TicketMessageId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `FileName`        varchar(200) NOT NULL,
                    `ContentType`     varchar(50) NOT NULL,
                    `SizeBytes`       bigint NOT NULL,
                    `DataBase64`      longtext NOT NULL,
                    `UploadedById`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `CreatedAt`       datetime(6) NOT NULL,
                    PRIMARY KEY (`AttachmentId`),
                    INDEX `IX_TicketAttachment_TicketId` (`TicketId`),
                    INDEX `IX_TicketAttachment_TicketMessageId` (`TicketMessageId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);

            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `CoachMesocycleDistribution` (
                    `CoachMesocycleDistributionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CoachId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `MesocycleType`  varchar(30) NOT NULL,
                    `FisicaGeneral`  double NOT NULL,
                    `FisicaEspecial` double NOT NULL,
                    `Tecnica`        double NOT NULL,
                    `Tactica`        double NOT NULL,
                    `Teorica`        double NOT NULL,
                    `Psicologica`    double NOT NULL,
                    `UpdatedAt`      datetime(6) NOT NULL,
                    PRIMARY KEY (`CoachMesocycleDistributionId`),
                    UNIQUE INDEX `IX_CoachMesocycleDistribution_Coach_Type` (`CoachId`, `MesocycleType`)
                ) CHARACTER SET = utf8mb4;
                """, ct);

            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `AthleteVpm` (
                    `AthleteId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `BaseVpm`     int NOT NULL,
                    `UpdatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `UpdatedAt`   datetime(6) NOT NULL,
                    PRIMARY KEY (`AthleteId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);

            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `CoachMicroTemplate` (
                    `CoachMicroTemplateId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CoachId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `TypeKey`   varchar(30) NOT NULL,
                    `Json`      longtext NOT NULL,
                    `UpdatedAt` datetime(6) NOT NULL,
                    PRIMARY KEY (`CoachMicroTemplateId`),
                    UNIQUE INDEX `IX_CoachMicroTemplate_Coach_Type` (`CoachId`, `TypeKey`)
                ) CHARACTER SET = utf8mb4;
                """, ct);

            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `TechnicalNameOverride` (
                    `TechnicalNameOverrideId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `ComponentKey` varchar(30) NOT NULL,
                    `Code`         varchar(20) NOT NULL,
                    `Name`         varchar(80) NOT NULL,
                    `UpdatedById`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `UpdatedAt`    datetime(6) NOT NULL,
                    PRIMARY KEY (`TechnicalNameOverrideId`),
                    UNIQUE INDEX `IX_TechnicalNameOverride_Key_Code` (`ComponentKey`, `Code`)
                ) CHARACTER SET = utf8mb4;
                """, ct);

            // Montaje del ejercicio en la cancha (modalidad, cajón, color, distancia, mano).
            await EnsureColumnAsync("SessionSection", "Modality", "varchar(15) NULL", ct);
            await EnsureColumnAsync("SessionSection", "Box", "int NULL", ct);
            await EnsureColumnAsync("SessionSection", "BallColor", "varchar(10) NULL", ct);
            await EnsureColumnAsync("SessionSection", "Distance", "varchar(10) NULL", ct);
            await EnsureColumnAsync("SessionSection", "RightHandPercent", "int NULL", ct);

            // Prueba de tiempo de 10 bolas y sesión de referencia del atleta (VPM).
            await EnsureColumnAsync("AthleteVpm", "SecondsPerBall", "double NULL", ct);
            await EnsureColumnAsync("AthleteVpm", "SessionMinutes", "int NULL", ct);
            await EnsureColumnAsync("AthleteVpm", "PhysicalMinutes", "int NULL", ct);
            await EnsureColumnAsync("AthleteVpm", "TheoryMinutes", "int NULL", ct);
            await EnsureColumnAsync("AthleteVpm", "PsychologyMinutes", "int NULL", ct);
            await EnsureColumnAsync("AthleteVpm", "VpmSource", "varchar(10) NULL", ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `AthleteThrowTimeTest` (
                    `AthleteThrowTimeTestId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`      char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CoachId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `TestDate`       datetime(6) NOT NULL,
                    `ThrowsJson`     text NOT NULL,
                    `SetupAverage`   double NOT NULL,
                    `GestureAverage` double NOT NULL,
                    `CollectAverage` double NOT NULL,
                    `SecondsPerBall` double NOT NULL,
                    `Notes`          varchar(500) NULL,
                    PRIMARY KEY (`AthleteThrowTimeTestId`),
                    INDEX `IX_AthleteThrowTimeTest_Athlete` (`AthleteId`, `TestDate`)
                ) CHARACTER SET = utf8mb4;
                """, ct);

            // Nombres de microciclos base y mesociclos definidos en el back office.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `PlanningTypeName` (
                    `PlanningTypeNameId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Kind`        varchar(10) NOT NULL,
                    `TypeKey`     varchar(30) NOT NULL,
                    `Name`        varchar(60) NOT NULL,
                    `Description` varchar(300) NULL,
                    `UpdatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `UpdatedAt`   datetime(6) NOT NULL,
                    PRIMARY KEY (`PlanningTypeNameId`),
                    UNIQUE INDEX `IX_PlanningTypeName_Kind_Key` (`Kind`, `TypeKey`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            BocciaCoaching.Services.Planning.PlanningNames.Load(await context.PlanningTypeNames.AsNoTracking()
                .Select(r => new BocciaCoaching.Services.Planning.PlanningNames.PlanningTypeNameRow(r.Kind, r.TypeKey, r.Name, r.Description))
                .ToListAsync(ct));

            // Macrociclo general del equipo (calendario con los atletas de cada evento).
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `TeamMacrocycle` (
                    `TeamMacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `TeamId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CoachId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Name`          varchar(150) NOT NULL,
                    `StartDate`     datetime(6) NOT NULL,
                    `EndDate`       datetime(6) NOT NULL,
                    `Notes`         varchar(1000) NULL,
                    `PlanningModel` varchar(20) NULL,
                    `AthleteIdsJson` text NOT NULL,
                    `CreatedAt`     datetime(6) NOT NULL,
                    `UpdatedAt`     datetime(6) NULL,
                    `GeneratedAt`   datetime(6) NULL,
                    PRIMARY KEY (`TeamMacrocycleId`),
                    INDEX `IX_TeamMacrocycle_Team` (`TeamId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `TeamMacrocycleEvent` (
                    `TeamMacrocycleEventId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `TeamMacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Name`      varchar(150) NOT NULL,
                    `Type`      varchar(30) NOT NULL,
                    `Level`     varchar(20) NULL,
                    `StartDate` datetime(6) NOT NULL,
                    `EndDate`   datetime(6) NOT NULL,
                    `Location`  varchar(200) NULL,
                    `Notes`     varchar(1000) NULL,
                    `AthleteIdsJson` text NOT NULL,
                    PRIMARY KEY (`TeamMacrocycleEventId`),
                    INDEX `IX_TeamMacrocycleEvent_Team` (`TeamMacrocycleId`),
                    CONSTRAINT `FK_TeamMacrocycleEvent_TeamMacrocycle` FOREIGN KEY (`TeamMacrocycleId`)
                        REFERENCES `TeamMacrocycle` (`TeamMacrocycleId`) ON DELETE CASCADE
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `TeamMacrocycleLink` (
                    `TeamMacrocycleLinkId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `TeamMacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `MacrocycleId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `SyncedAt`      datetime(6) NOT NULL,
                    PRIMARY KEY (`TeamMacrocycleLinkId`),
                    UNIQUE INDEX `IX_TeamMacrocycleLink_Athlete` (`TeamMacrocycleId`, `AthleteId`),
                    CONSTRAINT `FK_TeamMacrocycleLink_TeamMacrocycle` FOREIGN KEY (`TeamMacrocycleId`)
                        REFERENCES `TeamMacrocycle` (`TeamMacrocycleId`) ON DELETE CASCADE
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await EnsureColumnAsync("MacrocycleEvent", "TeamEventId",
                "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);

            // Evaluaciones con una mano o con ambas (simultánea).
            foreach (var table in new[] { "AssessStrength", "AssessDirection", "SaremasEvaluation" })
            {
                await EnsureColumnAsync(table, "HandMode", "varchar(10) NULL", ct);
                await EnsureColumnAsync(table, "Hand", "varchar(10) NULL", ct);
            }
            foreach (var table in new[] { "EvaluationDetailStrength", "EvaluationDetailDirection", "SaremasThrow" })
                await EnsureColumnAsync(table, "Hand", "varchar(10) NULL", ct);

            // SAREMAS+: posición de la cancha marcada para cada grupo de 6 lanzamientos.
            await EnsureColumnAsync("SaremasThrow", "PositionX", "double NULL", ct);
            await EnsureColumnAsync("SaremasThrow", "PositionY", "double NULL", ct);
            // Puntaje exacto (con decimales) del control de 0 a 100 %.
            await EnsureColumnAsync("SaremasThrow", "ScoreValue", "double NULL", ct);

            // Sesión de entrenamiento: reglas del equipo (ubicación, fotos, ritmo), aciertos por tanda,
            // ubicación al iniciar y retroalimentación del atleta.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `TeamTrainingSettings` (
                    `TeamId`            char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `RequireLocation`   tinyint(1) NOT NULL DEFAULT 0,
                    `VenueName`         varchar(150) NULL,
                    `VenueLatitude`     double NULL,
                    `VenueLongitude`    double NULL,
                    `VenueRadiusMeters` int NOT NULL DEFAULT 150,
                    `RequirePhotos`     tinyint(1) NOT NULL DEFAULT 0,
                    `MinPhotos`         int NOT NULL DEFAULT 1,
                    `EnforcePace`       tinyint(1) NOT NULL DEFAULT 1,
                    `UpdatedById`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `UpdatedAt`         datetime(6) NOT NULL,
                    PRIMARY KEY (`TeamId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await EnsureColumnAsync("SessionSection", "Hits", "int NULL", ct);
            await EnsureColumnAsync("SessionSection", "Meters", "double NULL", ct);

            // Notificaciones: título, categoría, fechas de creación / lectura / borrado y tipos nuevos.
            await EnsureColumnAsync("NotificationMessage", "Title", "varchar(150) NULL", ct);
            await EnsureColumnAsync("NotificationMessage", "Kind", "varchar(30) NULL", ct);
            await EnsureColumnAsync("NotificationMessage", "CreatedAt", "datetime(6) NULL", ct);
            await EnsureColumnAsync("NotificationMessage", "ReadAt", "datetime(6) NULL", ct);
            await EnsureColumnAsync("NotificationMessage", "HiddenAt", "datetime(6) NULL", ct);
            await EnsureColumnAsync("NotificationMessage", "Target", "varchar(200) NULL", ct);
            await context.Database.ExecuteSqlRawAsync("""
                INSERT IGNORE INTO `NotificationType` (`NotificationTypeId`, `Name`, `Description`, `Status`, `CreatedAt`) VALUES
                ('00000000-0000-0000-0000-0000000000B3', 'Entrenamiento', 'Sesiones programadas, canceladas o pendientes', 1, '2026-12-04'),
                ('00000000-0000-0000-0000-0000000000B4', 'Evaluación', 'Evaluaciones asignadas o terminadas', 1, '2026-12-04'),
                ('00000000-0000-0000-0000-0000000000B5', 'Retroalimentación', 'El atleta terminó su sesión y dejó su retroalimentación', 1, '2026-12-04'),
                ('00000000-0000-0000-0000-0000000000B6', 'Planificación', 'Macrociclos y microciclos asignados o actualizados', 1, '2026-12-04'),
                ('00000000-0000-0000-0000-0000000000B7', 'Equipo', 'Respuestas a invitaciones y cambios del equipo', 1, '2026-12-04');
                """, ct);
            // Las invitaciones ya respondidas (Status = 0) quedan como leídas.
            await context.Database.ExecuteSqlRawAsync(
                "UPDATE `NotificationMessage` SET `ReadAt` = UTC_TIMESTAMP(6) WHERE `ReadAt` IS NULL AND `Status` = 0", ct);
            await EnsureIndexAsync("NotificationMessage", "IX_NotificationMessage_Receiver_Inbox",
                "(`ReceiverId`, `HiddenAt`, `ReadAt`, `CreatedAt`)", ct);
            // Entrenamiento teórico: preguntas propias, cuestionarios, preguntas del cuestionario,
            // intentos del atleta y bloque teórico en la sesión.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `RuleQuestion` (
                    `RuleQuestionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `OwnerId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Type`        varchar(20) NOT NULL,
                    `Topic`       varchar(80) NOT NULL,
                    `Difficulty`  int NOT NULL DEFAULT 1,
                    `RuleRef`     varchar(40) NULL,
                    `Text`        text NOT NULL,
                    `OptionsJson` text NOT NULL,
                    `Explanation` text NULL,
                    `CreatedAt`   datetime(6) NOT NULL,
                    `UpdatedAt`   datetime(6) NULL,
                    PRIMARY KEY (`RuleQuestionId`),
                    INDEX `IX_RuleQuestion_Owner` (`OwnerId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `Quiz` (
                    `QuizId`           char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CoachId`          char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `TeamId`           char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `Title`            varchar(150) NOT NULL,
                    `Description`      varchar(1000) NULL,
                    `PassPercent`      int NOT NULL DEFAULT 70,
                    `ShuffleQuestions` tinyint(1) NOT NULL DEFAULT 0,
                    `ShuffleOptions`   tinyint(1) NOT NULL DEFAULT 0,
                    `IsArchived`       tinyint(1) NOT NULL DEFAULT 0,
                    `CreatedAt`        datetime(6) NOT NULL,
                    `UpdatedAt`        datetime(6) NULL,
                    PRIMARY KEY (`QuizId`),
                    INDEX `IX_Quiz_Coach` (`CoachId`, `IsArchived`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `QuizItem` (
                    `QuizItemId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `QuizId`      char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Order`       int NOT NULL,
                    `Points`      double NOT NULL DEFAULT 1,
                    `SourceId`    varchar(60) NULL,
                    `Type`        varchar(20) NOT NULL,
                    `Topic`       varchar(80) NULL,
                    `RuleRef`     varchar(40) NULL,
                    `Text`        text NOT NULL,
                    `OptionsJson` text NOT NULL,
                    `Explanation` text NULL,
                    PRIMARY KEY (`QuizItemId`),
                    INDEX `IX_QuizItem_Quiz` (`QuizId`, `Order`),
                    CONSTRAINT `FK_QuizItem_Quiz` FOREIGN KEY (`QuizId`) REFERENCES `Quiz` (`QuizId`) ON DELETE CASCADE
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `QuizAttempt` (
                    `QuizAttemptId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `QuizId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `SessionPartId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `StartedAt`     datetime(6) NOT NULL,
                    `SubmittedAt`   datetime(6) NULL,
                    `Score`         double NOT NULL DEFAULT 0,
                    `MaxScore`      double NOT NULL DEFAULT 0,
                    `Percent`       double NOT NULL DEFAULT 0,
                    `Status`        varchar(20) NOT NULL,
                    `AnswersJson`   text NOT NULL,
                    `GradedById`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `GradedAt`      datetime(6) NULL,
                    PRIMARY KEY (`QuizAttemptId`),
                    INDEX `IX_QuizAttempt_Quiz` (`QuizId`, `SubmittedAt`),
                    INDEX `IX_QuizAttempt_Athlete_Part` (`AthleteId`, `SessionPartId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await EnsureColumnAsync("SessionPart", "QuizId", "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);

            // Agenda del entrenador: actividades propias.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `CoachActivity` (
                    `CoachActivityId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CoachId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `TeamId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `Title`     varchar(150) NOT NULL,
                    `Type`      varchar(30) NOT NULL,
                    `StartAt`   datetime(6) NOT NULL,
                    `EndAt`     datetime(6) NOT NULL,
                    `AllDay`    tinyint(1) NOT NULL DEFAULT 0,
                    `Location`  varchar(200) NULL,
                    `Notes`     varchar(2000) NULL,
                    `CreatedAt` datetime(6) NOT NULL,
                    `UpdatedAt` datetime(6) NULL,
                    PRIMARY KEY (`CoachActivityId`),
                    INDEX `IX_CoachActivity_Coach_Start` (`CoachId`, `StartAt`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // SAREMAS+: pruebas diseñadas por el entrenador.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `SaremasTemplate` (
                    `SaremasTemplateId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CoachId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Name`        varchar(120) NOT NULL,
                    `Description` varchar(500) NULL,
                    `PlanJson`    text NOT NULL,
                    `IsArchived`  tinyint(1) NOT NULL DEFAULT 0,
                    `CreatedAt`   datetime(6) NOT NULL,
                    `UpdatedAt`   datetime(6) NULL,
                    PRIMARY KEY (`SaremasTemplateId`),
                    INDEX `IX_SaremasTemplate_Coach` (`CoachId`, `IsArchived`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Logros del atleta (medallas y torneos).
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `AthleteAchievement` (
                    `AthleteAchievementId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Tournament` varchar(200) NOT NULL,
                    `EventDate`  datetime(6) NOT NULL,
                    `Level`      varchar(20) NOT NULL,
                    `Location`   varchar(150) NULL,
                    `Category`   varchar(20) NULL,
                    `Modality`   varchar(20) NULL,
                    `Medal`      varchar(20) NOT NULL,
                    `Position`   int NULL,
                    `CoachId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `CoachName`  varchar(150) NULL,
                    `Notes`      varchar(1000) NULL,
                    `CreatedAt`  datetime(6) NOT NULL,
                    `UpdatedAt`  datetime(6) NULL,
                    PRIMARY KEY (`AthleteAchievementId`),
                    INDEX `IX_AthleteAchievement_Athlete_Date` (`AthleteId`, `EventDate`),
                    INDEX `IX_AthleteAchievement_Coach` (`CoachId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Equipo o club con el que el atleta ganó el logro.
            await EnsureColumnAsync("AthleteAchievement", "TeamId", "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);
            await EnsureColumnAsync("AthleteAchievement", "TeamName", "varchar(150) NULL", ct);
            // Logros registrados antes de este cambio: se toma el equipo del
            // entrenador marcado (si el atleta sigue en él). Solo los anteriores,
            // para no cambiar los que el atleta deje sin equipo a propósito.
            await context.Database.ExecuteSqlRawAsync("""
                UPDATE `AthleteAchievement` a
                JOIN `Team` t ON t.`CoachId` = a.`CoachId`
                JOIN `TeamUser` tu ON tu.`TeamId` = t.`TeamId` AND tu.`UserId` = a.`AthleteId`
                SET a.`TeamId` = t.`TeamId`, a.`TeamName` = LEFT(t.`NameTeam`, 150)
                WHERE a.`TeamId` IS NULL AND a.`TeamName` IS NULL AND a.`CoachId` IS NOT NULL
                  AND a.`CreatedAt` < '2026-12-08';
                """, ct);
            // Varios entrenadores por logro (selección, región y club). Los logros anteriores pasan su
            // único entrenador a la tabla nueva una sola vez.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `AthleteAchievementCoach` (
                    `AthleteAchievementCoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteAchievementId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CoachId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `CoachName`     varchar(150) NULL,
                    `TeamName`      varchar(150) NULL,
                    `ShowOnProfile` tinyint(1) NOT NULL DEFAULT 1,
                    `CreatedAt`     datetime(6) NOT NULL,
                    PRIMARY KEY (`AthleteAchievementCoachId`),
                    INDEX `IX_AthleteAchievementCoach_Achievement` (`AthleteAchievementId`),
                    INDEX `IX_AthleteAchievementCoach_Coach` (`CoachId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                INSERT INTO `AthleteAchievementCoach`
                    (`AthleteAchievementCoachId`, `AthleteAchievementId`, `CoachId`, `CoachName`, `TeamName`, `ShowOnProfile`, `CreatedAt`)
                SELECT UUID(), a.`AthleteAchievementId`, a.`CoachId`, a.`CoachName`, a.`TeamName`, 1, a.`CreatedAt`
                FROM `AthleteAchievement` a
                WHERE (a.`CoachId` IS NOT NULL OR a.`CoachName` IS NOT NULL)
                  AND NOT EXISTS (SELECT 1 FROM `AthleteAchievementCoach` c WHERE c.`AthleteAchievementId` = a.`AthleteAchievementId`);
                """, ct);
            await EnsureColumnAsync("SaremasEvaluation", "TemplateId", "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);
            await EnsureColumnAsync("SaremasEvaluation", "TemplateName", "varchar(120) NULL", ct);
            await EnsureColumnAsync("SaremasEvaluation", "PlanJson", "text NULL", ct);
            await EnsureColumnAsync("TrainingSession", "StartLatitude", "double NULL", ct);
            await EnsureColumnAsync("TrainingSession", "StartLongitude", "double NULL", ct);
            await EnsureColumnAsync("TrainingSession", "StartDistanceMeters", "double NULL", ct);
            await EnsureColumnAsync("TrainingSession", "AthleteRpe", "int NULL", ct);
            // RPE de fatiga al iniciar, y RPE y foto de cada bloque.
            await EnsureColumnAsync("TrainingSession", "StartFatigueRpe", "int NULL", ct);
            // Intensidad que espera el entrenador (calibración con el RPE del atleta).
            await EnsureColumnAsync("TrainingSession", "PlannedRpe", "int NULL", ct);
            await EnsureColumnAsync("TrainingSession", "PlannedRpeAt", "datetime(6) NULL", ct);
            // Sesión conducida por el entrenador y aciertos que contó él.
            await EnsureColumnAsync("TrainingSession", "StartedByCoachId", "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);
            await EnsureColumnAsync("SessionSection", "CoachHits", "int NULL", ct);
            await EnsureColumnAsync("SessionSection", "CoachHitsAt", "datetime(6) NULL", ct);
            // Tandas: un ejercicio dividido en tandas (p. ej. 100 lanzamientos = 10 tandas de 10).
            await EnsureColumnAsync("SessionSection", "SetGroupId", "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);
            await EnsureColumnAsync("SessionSection", "SetIndex", "int NULL", ct);
            await EnsureColumnAsync("SessionSection", "SetCount", "int NULL", ct);
            await EnsureColumnAsync("SessionSection", "SetSize", "int NULL", ct);
            await EnsureColumnAsync("TeamTrainingSettings", "ThrowsPerSet", "int NULL", ct);
            // Meta del ejercicio: aciertos mínimos por tanda o "solo aciertos" con volumen abierto.
            await EnsureColumnAsync("SessionSection", "GoalMode", "varchar(12) NULL", ct);
            await EnsureColumnAsync("SessionSection", "MinHits", "int NULL", ct);
            await EnsureColumnAsync("SessionSection", "TargetHits", "int NULL", ct);
            await EnsureColumnAsync("SessionSection", "PlannedThrows", "int NULL", ct);
            // Ubicación de la blanca en la cancha (cm), para las distancias lineal y diagonal.
            await EnsureColumnAsync("SessionSection", "JackX", "int NULL", ct);
            await EnsureColumnAsync("SessionSection", "JackY", "int NULL", ct);
            // Ejecución adaptativa: bienestar pre/post (atleta y auxiliar), pausas y orden de los bloques.
            foreach (var col in new[] { "StartWellbeing", "EndFatigueRpe", "EndWellbeing", "AssistantStartFatigue",
                         "AssistantStartWellbeing", "AssistantEndFatigue", "AssistantEndWellbeing" })
                await EnsureColumnAsync("TrainingSession", col, "int NULL", ct);
            await EnsureColumnAsync("TrainingSession", "PausedAt", "datetime(6) NULL", ct);
            await EnsureColumnAsync("TrainingSession", "PausedSeconds", "int NOT NULL DEFAULT 0", ct);
            await EnsureColumnAsync("SessionPart", "PlayOrder", "int NULL", ct);
            // Semana por secuencia: número de la sesión y marcas de día (festivo, partido simulado, evaluación).
            await EnsureColumnAsync("TrainingSession", "Sequence", "int NULL", ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `MicrocycleDayMark` (
                    `MicrocycleDayMarkId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `MicrocycleId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `DayOfWeek`           varchar(12) NOT NULL,
                    `Kind`                varchar(20) NOT NULL,
                    `Note`                varchar(200) NULL,
                    `CreatedById`         char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `CreatedAt`           datetime(6) NOT NULL,
                    PRIMARY KEY (`MicrocycleDayMarkId`),
                    UNIQUE KEY `UX_MicrocycleDayMark_Day` (`MicrocycleId`, `DayOfWeek`)
                ) CHARACTER SET utf8mb4;
                """, ct);
            // Autorizaciones de doble carga (Selección vs. equipo regional, liga o club).
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `DoubleLoadRequest` (
                    `DoubleLoadRequestId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Date`            datetime(6) NOT NULL,
                    `RequesterId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `RequesterTeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `MicrocycleId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `NationalTeamId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Reason`          varchar(500) NULL,
                    `Status`          varchar(12) NOT NULL,
                    `DecidedById`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `DecidedAt`       datetime(6) NULL,
                    `DecisionNote`    varchar(500) NULL,
                    `CreatedAt`       datetime(6) NOT NULL,
                    `UpdatedAt`       datetime(6) NOT NULL,
                    PRIMARY KEY (`DoubleLoadRequestId`),
                    KEY `IX_DoubleLoadRequest_Athlete_Date` (`AthleteId`, `Date`),
                    KEY `IX_DoubleLoadRequest_National` (`NationalTeamId`, `Status`)
                ) CHARACTER SET utf8mb4;
                """, ct);
            // Banco de ejercicios (los del Modelo COA salen del catálogo técnico).
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `BankExercise` (
                    `BankExerciseId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `OwnerId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `TeamId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `ComponentKey`  varchar(20) NOT NULL,
                    `Code`          varchar(10) NOT NULL,
                    `Name`          varchar(80) NOT NULL,
                    `Objective`     varchar(500) NULL,
                    `Description`   varchar(2000) NULL,
                    `Method`        varchar(30) NOT NULL,
                    `Modalities`    varchar(60) NULL,
                    `Categories`    varchar(30) NULL,
                    `Level`         varchar(15) NOT NULL,
                    `DefaultThrows` int NULL,
                    `ThrowsPerSet`  int NULL,
                    `GoalMode`      varchar(10) NULL,
                    `MinHitsPerSet` int NULL,
                    `TargetHits`    int NULL,
                    `Modality`      varchar(15) NULL,
                    `Box`           int NULL,
                    `Distance`      varchar(10) NULL,
                    `Meters`        double NULL,
                    `JackX`         int NULL,
                    `JackY`         int NULL,
                    `Visibility`    varchar(10) NOT NULL,
                    `CreatedAt`     datetime(6) NOT NULL,
                    `UpdatedAt`     datetime(6) NOT NULL,
                    `DeletedAt`     datetime(6) NULL,
                    PRIMARY KEY (`BankExerciseId`),
                    KEY `IX_BankExercise_Owner` (`OwnerId`),
                    KEY `IX_BankExercise_Visibility` (`Visibility`, `DeletedAt`)
                ) CHARACTER SET utf8mb4;
                """, ct);
            // Jugada animada del ejercicio (banco y sesiones).
            await EnsureColumnAsync("BankExercise", "PlayJson", "text NULL", ct);
            // Compartir información de un atleta entre entrenadores (con su aprobación).
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `DataShare` (
                    `DataShareId`      char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `RecipientCoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `OwnerCoachId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `RequestedById`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Initiator`        varchar(12) NOT NULL,
                    `Scopes`           varchar(80) NOT NULL,
                    `Mode`             varchar(10) NOT NULL,
                    `DurationDays`     int NULL,
                    `ExpiresAt`        datetime(6) NULL,
                    `ItemsJson`        text NULL,
                    `Message`          varchar(300) NULL,
                    `Status`           varchar(12) NOT NULL,
                    `CreatedAt`        datetime(6) NOT NULL,
                    `DecidedAt`        datetime(6) NULL,
                    `RevokedAt`        datetime(6) NULL,
                    `RevokedById`      char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    PRIMARY KEY (`DataShareId`),
                    KEY `IX_DataShare_Athlete` (`AthleteId`),
                    KEY `IX_DataShare_Recipient` (`RecipientCoachId`, `Status`)
                ) CHARACTER SET utf8mb4;
                """, ct);
            // Bloques propios del entrenador en su banco de ejercicios.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `BankBlock` (
                    `BankBlockId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `OwnerId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Key`         varchar(20) NOT NULL,
                    `Name`        varchar(40) NOT NULL,
                    `Order`       int NOT NULL DEFAULT 0,
                    `CreatedAt`   datetime(6) NOT NULL,
                    PRIMARY KEY (`BankBlockId`),
                    UNIQUE KEY `UX_BankBlock_Key` (`Key`),
                    KEY `IX_BankBlock_Owner` (`OwnerId`)
                ) CHARACTER SET utf8mb4;
                """, ct);
            await EnsureColumnAsync("SessionSection", "PlayJson", "text NULL", ct);
            // Ejercicios base del Modelo COA editados en el back office.
            await EnsureColumnAsync("BankExercise", "BaseKey", "varchar(40) NULL", ct);
            // Hora programada (varias sesiones el mismo día).
            await EnsureColumnAsync("TrainingSession", "ScheduledTime", "varchar(5) NULL", ct);

            // Calibración de boccias (atletas BC3): cada bola y sus mediciones altura → distancia.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `BocciaBall` (
                    `BocciaBallId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Color`        varchar(10) NOT NULL,
                    `Name`         varchar(60) NOT NULL,
                    `Notes`        varchar(200) NULL,
                    `Selected`     tinyint(1) NOT NULL DEFAULT 0,
                    `CreatedAt`    datetime(6) NOT NULL,
                    `UpdatedAt`    datetime(6) NULL,
                    PRIMARY KEY (`BocciaBallId`),
                    INDEX `IX_BocciaBall_Athlete` (`AthleteId`, `Color`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `BocciaBallCalibration` (
                    `BocciaBallCalibrationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `BocciaBallId`            char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `RampHeightCm`            double NOT NULL,
                    `DistanceCm`              double NOT NULL,
                    `MeasuredAt`              datetime(6) NOT NULL,
                    `Floor`                   varchar(12) NOT NULL DEFAULT 'baldosa',
                    PRIMARY KEY (`BocciaBallCalibrationId`),
                    INDEX `IX_BocciaBallCalibration_Ball` (`BocciaBallId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Tipo de piso de cada medición (baldosa, taraflex, madera): las existentes quedan en baldosa.
            await EnsureColumnAsync("BocciaBallCalibration", "Floor", "varchar(12) NOT NULL DEFAULT 'baldosa'", ct);
            await EnsureColumnAsync("BocciaBallCalibration", "IsOut", "tinyint(1) NOT NULL DEFAULT 0", ct);
            // Evaluaciones de fuerza cargadas desde la planilla de Excel hecha a mano.
            await EnsureColumnAsync("AssessStrength", "Source", "varchar(20) NULL", ct);
            await EnsureColumnAsync("EvaluationDetailStrength", "Deviation", "int NULL", ct);
            // Macro compartido: solicitudes de cambio y chat del macro.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `MacrocycleChangeRequest` (
                    `MacrocycleChangeRequestId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `MacrocycleId`              char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `RequesterId`               char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `TargetKind`                varchar(12) NOT NULL,
                    `TargetId`                  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `TargetLabel`               varchar(120) NOT NULL,
                    `Field`                     varchar(20) NOT NULL,
                    `CurrentValue`              varchar(200) NULL,
                    `ProposedValue`             varchar(200) NOT NULL,
                    `ProposedLoad`              double NULL,
                    `ProposedMicroTypeId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `PayloadJson`               text NULL,
                    `Reason`                    varchar(1000) NOT NULL,
                    `Status`                    varchar(12) NOT NULL,
                    `DecidedById`               char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `DecidedAt`                 datetime(6) NULL,
                    `DecisionNote`              varchar(500) NULL,
                    `CreatedAt`                 datetime(6) NOT NULL,
                    `UpdatedAt`                 datetime(6) NOT NULL,
                    PRIMARY KEY (`MacrocycleChangeRequestId`),
                    INDEX `IX_MacrocycleChangeRequest_Macro` (`MacrocycleId`, `Status`, `UpdatedAt`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `MacrocycleComment` (
                    `MacrocycleCommentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `MacrocycleId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `ChangeRequestId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `AuthorId`            char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Text`                varchar(2000) NOT NULL,
                    `CreatedAt`           datetime(6) NOT NULL,
                    PRIMARY KEY (`MacrocycleCommentId`),
                    INDEX `IX_MacrocycleComment_Macro` (`MacrocycleId`, `CreatedAt`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Comunidad (feed): publicaciones, imágenes, reacciones, comentarios, reportes y seguidores.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `FeedPost` (
                    `FeedPostId`      char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AuthorId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Text`            varchar(4000) NOT NULL,
                    `Audience`        varchar(12) NOT NULL,
                    `CountryCode`     varchar(8) NULL,
                    `SubdivisionCode` varchar(12) NULL,
                    `TeamId`          char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `ReactionCount`   int NOT NULL DEFAULT 0,
                    `CommentCount`    int NOT NULL DEFAULT 0,
                    `ReportCount`     int NOT NULL DEFAULT 0,
                    `HiddenAt`        datetime(6) NULL,
                    `HiddenReason`    varchar(300) NULL,
                    `CreatedAt`       datetime(6) NOT NULL,
                    `UpdatedAt`       datetime(6) NULL,
                    `DeletedAt`       datetime(6) NULL,
                    PRIMARY KEY (`FeedPostId`),
                    INDEX `IX_FeedPost_Created` (`CreatedAt`),
                    INDEX `IX_FeedPost_Author` (`AuthorId`, `CreatedAt`),
                    INDEX `IX_FeedPost_Audience` (`Audience`, `CountryCode`, `SubdivisionCode`, `CreatedAt`),
                    INDEX `IX_FeedPost_Team` (`TeamId`, `CreatedAt`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `FeedPostImage` (
                    `FeedPostImageId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FeedPostId`      char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Position`        int NOT NULL,
                    `ContentType`     varchar(40) NOT NULL,
                    `SizeBytes`       int NOT NULL,
                    `Data`            longblob NOT NULL,
                    `CreatedAt`       datetime(6) NOT NULL,
                    PRIMARY KEY (`FeedPostImageId`),
                    INDEX `IX_FeedPostImage_Post` (`FeedPostId`, `Position`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `FeedReaction` (
                    `FeedReactionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FeedPostId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `UserId`         char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Kind`           varchar(12) NOT NULL,
                    `CreatedAt`      datetime(6) NOT NULL,
                    PRIMARY KEY (`FeedReactionId`),
                    UNIQUE INDEX `UX_FeedReaction_PostUser` (`FeedPostId`, `UserId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `FeedComment` (
                    `FeedCommentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FeedPostId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AuthorId`      char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Text`          varchar(2000) NOT NULL,
                    `CreatedAt`     datetime(6) NOT NULL,
                    `DeletedAt`     datetime(6) NULL,
                    PRIMARY KEY (`FeedCommentId`),
                    INDEX `IX_FeedComment_Post` (`FeedPostId`, `CreatedAt`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `FeedCommentReaction` (
                    `FeedCommentReactionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FeedCommentId`         char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `UserId`                char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Kind`                  varchar(12) NOT NULL,
                    `CreatedAt`             datetime(6) NOT NULL,
                    PRIMARY KEY (`FeedCommentReactionId`),
                    UNIQUE INDEX `UX_FeedCommentReaction_CommentUser` (`FeedCommentId`, `UserId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `FeedReport` (
                    `FeedReportId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FeedPostId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `ReporterId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Reason`       varchar(20) NOT NULL,
                    `Details`      varchar(500) NULL,
                    `Status`       varchar(12) NOT NULL,
                    `ResolvedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `ResolvedAt`   datetime(6) NULL,
                    `CreatedAt`    datetime(6) NOT NULL,
                    PRIMARY KEY (`FeedReportId`),
                    INDEX `IX_FeedReport_Status` (`Status`, `CreatedAt`),
                    INDEX `IX_FeedReport_Post` (`FeedPostId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `UserFollow` (
                    `UserFollowId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FollowerId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FollowedId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CreatedAt`    datetime(6) NOT NULL,
                    PRIMARY KEY (`UserFollowId`),
                    UNIQUE INDEX `UX_UserFollow_Pair` (`FollowerId`, `FollowedId`),
                    INDEX `IX_UserFollow_Followed` (`FollowedId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Verificación de perfil: solicitudes y sus archivos (se borran al decidir).
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `ProfileVerification` (
                    `ProfileVerificationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `UserId`                char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Role`                  varchar(12) NOT NULL,
                    `Status`                varchar(12) NOT NULL,
                    `FullName`              varchar(120) NOT NULL,
                    `BirthDate`             datetime(6) NULL,
                    `DocumentType`          varchar(20) NOT NULL,
                    `DocumentLast4`         varchar(8) NOT NULL,
                    `Category`              varchar(10) NULL,
                    `Club`                  varchar(120) NULL,
                    `ProofKind`             varchar(30) NOT NULL,
                    `EndorserCoachId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `EndorsementStatus`     varchar(10) NULL,
                    `EndorsedAt`            datetime(6) NULL,
                    `ConsentAt`             datetime(6) NOT NULL,
                    `SubmittedAt`           datetime(6) NOT NULL,
                    `ReviewedAt`            datetime(6) NULL,
                    `ReviewerId`            char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `ReviewNote`            varchar(500) NULL,
                    `ChecksJson`            text NULL,
                    PRIMARY KEY (`ProfileVerificationId`),
                    INDEX `IX_ProfileVerification_User` (`UserId`, `SubmittedAt`),
                    INDEX `IX_ProfileVerification_Status` (`Status`, `SubmittedAt`),
                    INDEX `IX_ProfileVerification_Endorser` (`EndorserCoachId`, `EndorsementStatus`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `ProfileVerificationFile` (
                    `ProfileVerificationFileId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `ProfileVerificationId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Kind`                      varchar(12) NOT NULL,
                    `ContentType`               varchar(60) NOT NULL,
                    `SizeBytes`                 int NOT NULL,
                    `Data`                      longtext NOT NULL,
                    `CreatedAt`                 datetime(6) NOT NULL,
                    PRIMARY KEY (`ProfileVerificationFileId`),
                    INDEX `IX_ProfileVerificationFile_Verification` (`ProfileVerificationId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Pagos manuales (transferencia, Nequi, PayPal...) que se validan en el back office.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `ManualPayment` (
                    `ManualPaymentId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `UserId`                char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `SubscriptionTypeId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Period`                varchar(10) NOT NULL,
                    `Method`                varchar(20) NOT NULL,
                    `AmountInCents`         bigint NOT NULL,
                    `Currency`              varchar(3) NOT NULL,
                    `PaidAt`                datetime(6) NOT NULL,
                    `Reference`             varchar(80) NULL,
                    `UserNote`              varchar(500) NULL,
                    `Status`                varchar(12) NOT NULL,
                    `SubmittedAt`           datetime(6) NOT NULL,
                    `ReviewedAt`            datetime(6) NULL,
                    `ReviewerId`            char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `RejectReason`          varchar(500) NULL,
                    `AdminNote`             varchar(500) NULL,
                    `ReceivedAmountInCents` bigint NULL,
                    `ReceivedCurrency`      varchar(3) NULL,
                    `PaymentId`             char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `SubscriptionId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `ActivatedUntil`        datetime(6) NULL,
                    PRIMARY KEY (`ManualPaymentId`),
                    INDEX `IX_ManualPayment_User` (`UserId`, `SubmittedAt`),
                    INDEX `IX_ManualPayment_Status` (`Status`, `SubmittedAt`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `ManualPaymentReceipt` (
                    `ManualPaymentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `ContentType`     varchar(60) NOT NULL,
                    `SizeBytes`       int NOT NULL,
                    `Data`            longtext NOT NULL,
                    `CreatedAt`       datetime(6) NOT NULL,
                    PRIMARY KEY (`ManualPaymentId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `PaymentMethodSetting` (
                    `Key`       varchar(20) NOT NULL,
                    `Name`      varchar(60) NOT NULL,
                    `Details`   varchar(1000) NULL,
                    `Link`      varchar(300) NULL,
                    `Currency`  varchar(3) NOT NULL,
                    `Enabled`   tinyint(1) NOT NULL,
                    `SortOrder` int NOT NULL,
                    `UpdatedAt` datetime(6) NULL,
                    PRIMARY KEY (`Key`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Medios de pago iniciales: apagados y sin datos hasta que se llenen en el back office.
            await context.Database.ExecuteSqlRawAsync("""
                INSERT IGNORE INTO `PaymentMethodSetting` (`Key`, `Name`, `Currency`, `Enabled`, `SortOrder`) VALUES
                    ('bancolombia', 'Bancolombia', 'COP', 0, 1),
                    ('nequi', 'Nequi', 'COP', 0, 2),
                    ('daviplata', 'Daviplata', 'COP', 0, 3),
                    ('paypal', 'PayPal', 'USD', 0, 4),
                    ('wise', 'Wise', 'USD', 0, 5)
                """, ct);
            // Entidades (federaciones, ligas, clubes) con paquete de cupos y su rol de administrador.
            await context.Database.ExecuteSqlRawAsync(
                "INSERT IGNORE INTO `Rol` (`RolId`, `Description`) VALUES ('00000000-0000-0000-0000-000000000006', 'Entidad')", ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `Organization` (
                    `OrganizationId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Name`               varchar(120) NOT NULL,
                    `Kind`               varchar(20) NOT NULL,
                    `Country`            varchar(60) NULL,
                    `SubscriptionTypeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `CoachSeats`         int NOT NULL,
                    `AthleteSeats`       int NOT NULL,
                    `EndsAt`             datetime(6) NULL,
                    `Status`             varchar(12) NOT NULL,
                    `Notes`              varchar(1000) NULL,
                    `CreatedAt`          datetime(6) NOT NULL,
                    `UpdatedAt`          datetime(6) NULL,
                    PRIMARY KEY (`OrganizationId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `OrganizationMember` (
                    `OrganizationMemberId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `OrganizationId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `UserId`               char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `Email`                varchar(200) NULL,
                    `Role`                 varchar(10) NOT NULL,
                    `Status`               varchar(10) NOT NULL,
                    `TeamId`               char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `InvitedById`          char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `InvitedAt`            datetime(6) NOT NULL,
                    `JoinedAt`             datetime(6) NULL,
                    `EndedAt`              datetime(6) NULL,
                    PRIMARY KEY (`OrganizationMemberId`),
                    INDEX `IX_OrganizationMember_Org` (`OrganizationId`, `Status`),
                    INDEX `IX_OrganizationMember_User` (`UserId`, `Status`),
                    INDEX `IX_OrganizationMember_Email` (`Email`, `Status`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await EnsureColumnAsync("Team", "OrganizationId", "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);
            // Perfil de la entidad (identidad, ubicación, datos legales, representante y afiliaciones).
            await EnsureColumnAsync("Organization", "ShortName", "varchar(20) NULL", ct);
            await EnsureColumnAsync("Organization", "Description", "varchar(1000) NULL", ct);
            await EnsureColumnAsync("Organization", "Logo", "longtext NULL", ct);
            await EnsureColumnAsync("Organization", "Website", "varchar(300) NULL", ct);
            await EnsureColumnAsync("Organization", "Social", "varchar(200) NULL", ct);
            await EnsureColumnAsync("Organization", "CountryCode", "varchar(2) NULL", ct);
            await EnsureColumnAsync("Organization", "SubdivisionCode", "varchar(10) NULL", ct);
            await EnsureColumnAsync("Organization", "SubdivisionName", "varchar(80) NULL", ct);
            await EnsureColumnAsync("Organization", "MunicipalityCode", "varchar(10) NULL", ct);
            await EnsureColumnAsync("Organization", "MunicipalityName", "varchar(80) NULL", ct);
            await EnsureColumnAsync("Organization", "City", "varchar(80) NULL", ct);
            await EnsureColumnAsync("Organization", "PostalCode", "varchar(20) NULL", ct);
            await EnsureColumnAsync("Organization", "Address", "varchar(200) NULL", ct);
            await EnsureColumnAsync("Organization", "ContactEmail", "varchar(200) NULL", ct);
            await EnsureColumnAsync("Organization", "Phone", "varchar(30) NULL", ct);
            await EnsureColumnAsync("Organization", "LegalName", "varchar(200) NULL", ct);
            await EnsureColumnAsync("Organization", "TaxIdType", "varchar(40) NULL", ct);
            await EnsureColumnAsync("Organization", "TaxId", "varchar(40) NULL", ct);
            await EnsureColumnAsync("Organization", "RegistryNumber", "varchar(80) NULL", ct);
            await EnsureColumnAsync("Organization", "RegistryIssuer", "varchar(120) NULL", ct);
            await EnsureColumnAsync("Organization", "FoundedOn", "datetime(6) NULL", ct);
            await EnsureColumnAsync("Organization", "RepName", "varchar(120) NULL", ct);
            await EnsureColumnAsync("Organization", "RepTitle", "varchar(80) NULL", ct);
            await EnsureColumnAsync("Organization", "RepDocType", "varchar(40) NULL", ct);
            await EnsureColumnAsync("Organization", "RepDocNumber", "varchar(40) NULL", ct);
            await EnsureColumnAsync("Organization", "AffiliationsJson", "text NULL", ct);
            // Back office: anuncios, pagos de entidades y auditoría de acciones del personal.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `Announcement` (
                    `AnnouncementId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Title`          varchar(150) NOT NULL,
                    `Message`        text NOT NULL,
                    `Audience`       varchar(40) NOT NULL,
                    `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `SendEmail`      tinyint(1) NOT NULL DEFAULT 0,
                    `SentById`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Recipients`     int NOT NULL DEFAULT 0,
                    `EmailsSent`     int NOT NULL DEFAULT 0,
                    `CreatedAt`      datetime(6) NOT NULL,
                    PRIMARY KEY (`AnnouncementId`),
                    INDEX `IX_Announcement_Created` (`CreatedAt`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `OrganizationPayment` (
                    `OrganizationPaymentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AmountInCents`  bigint NOT NULL,
                    `Currency`       varchar(8) NOT NULL,
                    `Method`         varchar(60) NULL,
                    `Reference`      varchar(120) NULL,
                    `Notes`          varchar(500) NULL,
                    `PaidAt`         datetime(6) NOT NULL,
                    `PreviousEndsAt` datetime(6) NULL,
                    `NewEndsAt`      datetime(6) NULL,
                    `RecordedById`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CreatedAt`      datetime(6) NOT NULL,
                    PRIMARY KEY (`OrganizationPaymentId`),
                    INDEX `IX_OrganizationPayment_Org` (`OrganizationId`, `PaidAt`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Recordatorios automáticos (sesiones y bienestar).
            await EnsureColumnAsync("User", "TimeZone", "varchar(60) NULL", ct);
            await EnsureColumnAsync("User", "Language", "varchar(5) NULL", ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `UserReminderSetting` (
                    `UserId`           char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `SessionReminders` tinyint(1) NOT NULL DEFAULT 1,
                    `WellnessReminders` tinyint(1) NOT NULL DEFAULT 1,
                    `WellnessHour`     int NOT NULL DEFAULT 7,
                    `UpdatedAt`        datetime(6) NULL,
                    PRIMARY KEY (`UserId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `ReportTemplate` (
                    `ReportTemplateId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Name`            varchar(120) NOT NULL,
                    `Description`     varchar(300) NULL,
                    `IsDefault`       tinyint(1) NOT NULL DEFAULT 0,
                    `ComponentsJson`  text NOT NULL,
                    `UpdatedById`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `CreatedAt`       datetime(6) NOT NULL,
                    `UpdatedAt`       datetime(6) NULL,
                    PRIMARY KEY (`ReportTemplateId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `Competition` (
                    `CompetitionId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Name`           varchar(200) NOT NULL,
                    `Level`          varchar(20) NOT NULL,
                    `Category`       varchar(20) NULL,
                    `Modality`       varchar(20) NULL,
                    `Location`       varchar(150) NULL,
                    `StartDate`      datetime(6) NOT NULL,
                    `EndDate`        datetime(6) NULL,
                    `Notes`          varchar(1000) NULL,
                    `Status`         varchar(12) NOT NULL,
                    `CreatedById`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `CreatedAt`      datetime(6) NOT NULL,
                    `UpdatedAt`      datetime(6) NULL,
                    PRIMARY KEY (`CompetitionId`),
                    INDEX `IX_Competition_CreatedById` (`CreatedById`),
                    INDEX `IX_Competition_OrganizationId` (`OrganizationId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `CompetitionAthlete` (
                    `CompetitionAthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CompetitionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Medal`         varchar(20) NULL,
                    `Position`      int NULL,
                    `AchievementId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `CreatedAt`     datetime(6) NOT NULL,
                    PRIMARY KEY (`CompetitionAthleteId`),
                    UNIQUE INDEX `UX_CompetitionAthlete` (`CompetitionId`, `AthleteId`),
                    INDEX `IX_CompetitionAthlete_AthleteId` (`AthleteId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Sede del catálogo de división política (municipio, departamento o país).
            await EnsureColumnAsync("Competition", "PlaceCode", "varchar(10) NULL", ct);
            // Tabla de participantes por categoría, con sus puestos.
            await EnsureColumnAsync("Competition", "ResultsPending", "tinyint(1) NOT NULL DEFAULT 0", ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `CompetitionEntry` (
                    `CompetitionEntryId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CompetitionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Event`         varchar(20) NOT NULL,
                    `Branch`        varchar(12) NOT NULL,
                    `Delegation`    varchar(150) NOT NULL,
                    `Position`      int NULL,
                    `CreatedAt`     datetime(6) NOT NULL,
                    `UpdatedAt`     datetime(6) NULL,
                    PRIMARY KEY (`CompetitionEntryId`),
                    INDEX `IX_CompetitionEntry_Competition` (`CompetitionId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `CompetitionEntryMember` (
                    `CompetitionEntryMemberId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CompetitionEntryId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CompetitionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `LinkedUserId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `FirstName`     varchar(100) NOT NULL,
                    `LastName`      varchar(100) NOT NULL,
                    `SortOrder`     int NOT NULL,
                    `AchievementId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    PRIMARY KEY (`CompetitionEntryMemberId`),
                    INDEX `IX_CompetitionEntryMember_Entry` (`CompetitionEntryId`),
                    INDEX `IX_CompetitionEntryMember_Competition` (`CompetitionId`),
                    INDEX `IX_CompetitionEntryMember_User` (`LinkedUserId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Rankings mundial y por países: publicaciones, filas y avisos "estoy en la lista".
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `RankingPublication` (
                    `RankingPublicationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Scope`       varchar(10) NOT NULL,
                    `CountryCode` varchar(2) NOT NULL DEFAULT '',
                    `Event`       varchar(20) NOT NULL,
                    `Branch`      varchar(12) NOT NULL,
                    `RankingDate` datetime(6) NOT NULL,
                    `Source`      varchar(150) NOT NULL,
                    `SourceUrl`   varchar(500) NULL,
                    `Status`      varchar(12) NOT NULL,
                    `PublishedAt` datetime(6) NULL,
                    `CreatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CreatedAt`   datetime(6) NOT NULL,
                    `UpdatedAt`   datetime(6) NULL,
                    PRIMARY KEY (`RankingPublicationId`),
                    UNIQUE INDEX `UX_RankingPublication_List` (`Scope`, `CountryCode`, `Event`, `Branch`, `RankingDate`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `RankingEntry` (
                    `RankingEntryId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `RankingPublicationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Position`      int NOT NULL,
                    `Name`          varchar(200) NOT NULL,
                    `CountryCode`   varchar(2) NULL,
                    `CountryText`   varchar(80) NULL,
                    `Region`        varchar(120) NULL,
                    `Points`        decimal(10,2) NULL,
                    `LinkedUserId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `LinkDismissed` tinyint(1) NOT NULL DEFAULT 0,
                    `SortOrder`     int NOT NULL,
                    PRIMARY KEY (`RankingEntryId`),
                    INDEX `IX_RankingEntry_Publication` (`RankingPublicationId`, `Position`),
                    INDEX `IX_RankingEntry_User` (`LinkedUserId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `RankingClaim` (
                    `RankingClaimId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `RankingEntryId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `RankingPublicationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `UserId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Status`     varchar(10) NOT NULL,
                    `CreatedAt`  datetime(6) NOT NULL,
                    `ResolvedAt` datetime(6) NULL,
                    PRIMARY KEY (`RankingClaimId`),
                    INDEX `IX_RankingClaim_Status` (`Status`, `CreatedAt`),
                    INDEX `IX_RankingClaim_User` (`UserId`, `RankingPublicationId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Funcionalidades apagadas para toda la app desde el back office (sin fila = disponible).
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `FeatureAvailability` (
                    `FeatureKey`  varchar(80) NOT NULL,
                    `Available`   tinyint(1) NOT NULL DEFAULT 1,
                    `UpdatedAt`   datetime(6) NOT NULL,
                    `UpdatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    PRIMARY KEY (`FeatureKey`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `CompetitionGuest` (
                    `CompetitionGuestId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CompetitionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FirstName`     varchar(100) NOT NULL,
                    `LastName`      varchar(100) NOT NULL,
                    `Category`      varchar(10) NULL,
                    `Email`         varchar(256) NULL,
                    `CreatedById`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CreatedAt`     datetime(6) NOT NULL,
                    `LinkedUserId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `LinkedAt`      datetime(6) NULL,
                    PRIMARY KEY (`CompetitionGuestId`),
                    INDEX `IX_CompetitionGuest_Competition` (`CompetitionId`),
                    INDEX `IX_CompetitionGuest_Email` (`Email`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `CompetitionMatch` (
                    `CompetitionMatchId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CompetitionId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `SourceKind`      varchar(8) NOT NULL,
                    `SourceId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CandidateUserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `SameCategory`    tinyint(1) NOT NULL DEFAULT 0,
                    `Status`          varchar(10) NOT NULL,
                    `CreatedAt`       datetime(6) NOT NULL,
                    `DecidedById`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `DecidedAt`       datetime(6) NULL,
                    PRIMARY KEY (`CompetitionMatchId`),
                    INDEX `IX_CompetitionMatch_Competition` (`CompetitionId`, `Status`),
                    INDEX `IX_CompetitionMatch_Source` (`SourceId`),
                    INDEX `IX_CompetitionMatch_Candidate` (`CandidateUserId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `ReminderLog` (
                    `ReminderLogId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `UserId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Kind`      varchar(20) NOT NULL,
                    `RefKey`    varchar(60) NOT NULL,
                    `CreatedAt` datetime(6) NOT NULL,
                    PRIMARY KEY (`ReminderLogId`),
                    UNIQUE INDEX `UX_ReminderLog` (`UserId`, `Kind`, `RefKey`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `AdminAuditLog` (
                    `AdminAuditLogId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `ActorId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Method`     varchar(8) NOT NULL,
                    `Path`       varchar(300) NOT NULL,
                    `Query`      varchar(300) NULL,
                    `StatusCode` int NOT NULL,
                    `CreatedAt`  datetime(6) NOT NULL,
                    PRIMARY KEY (`AdminAuditLogId`),
                    INDEX `IX_AdminAuditLog_Created` (`CreatedAt`),
                    INDEX `IX_AdminAuditLog_Actor` (`ActorId`, `CreatedAt`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Ficha de cada bola (todas las categorías) y registro de cambios del juego de bolas.
            // Moderación de la comunidad: rol Moderador, revisión de publicaciones e historial.
            await context.Database.ExecuteSqlRawAsync(
                "INSERT IGNORE INTO `Rol` (`RolId`, `Description`) VALUES ('00000000-0000-0000-0000-000000000005', 'Moderador')", ct);
            // Imágenes en S3: la ruta reemplaza al contenido guardado en la base de datos.
            await EnsureColumnAsync("FeedPostImage", "StorageKey", "varchar(200) NULL", ct);
            await EnsureColumnAsync("UserSignature", "StorageKey", "varchar(200) NULL", ct);
            await EnsureColumnAsync("TicketAttachment", "StorageKey", "varchar(200) NULL", ct);
            await EnsureColumnAsync("ManualPaymentReceipt", "StorageKey", "varchar(200) NULL", ct);
            await EnsureColumnAsync("ProfileVerificationFile", "StorageKey", "varchar(200) NULL", ct);
            // Planes separados por rol y con precio en pesos. Los que ya existían quedan en null (sirven para los dos
            // roles) hasta que el administrador los separe desde el back office.
            await EnsureColumnAsync("SubscriptionType", "Audience", "varchar(16) NULL", ct);
            await EnsureColumnAsync("SubscriptionType", "PriceCopInCents", "int NULL", ct);
            await EnsureColumnAsync("SubscriptionType", "AnnualPriceCopInCents", "int NULL", ct);
            await EnsureColumnAsync("FeedPost", "ModerationReason", "varchar(24) NULL", ct);
            await EnsureColumnAsync("FeedPost", "ReviewedAt", "datetime(6) NULL", ct);
            await EnsureColumnAsync("FeedPost", "ReviewedById", "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `FeedModerationLog` (
                    `FeedModerationLogId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FeedPostId`          char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `ModeratorId`         char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Action`              varchar(12) NOT NULL,
                    `Reason`              varchar(24) NULL,
                    `Note`                varchar(300) NULL,
                    `CreatedAt`           datetime(6) NOT NULL,
                    PRIMARY KEY (`FeedModerationLogId`),
                    INDEX `IX_FeedModerationLog_Created` (`CreatedAt`),
                    INDEX `IX_FeedModerationLog_Moderator` (`ModeratorId`, `CreatedAt`),
                    INDEX `IX_FeedModerationLog_Post` (`FeedPostId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Respuestas a comentarios de la comunidad.
            await EnsureColumnAsync("FeedComment", "ParentCommentId", "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);
            await EnsureColumnAsync("FeedComment", "ReplyToUserId", "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);
            // Comunidad: bloqueos (los lee cada consulta del feed), etiquetas, menciones, guardados y
            // reportes de comentarios.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `UserBlock` (
                    `UserBlockId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `BlockerId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `BlockedId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CreatedAt`   datetime(6) NOT NULL,
                    PRIMARY KEY (`UserBlockId`),
                    UNIQUE INDEX `UX_UserBlock_Pair` (`BlockerId`, `BlockedId`),
                    INDEX `IX_UserBlock_Blocked` (`BlockedId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Perfil de la comunidad: presentación, logros y experiencia, cada parte con su visibilidad.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `CommunityProfile` (
                    `UserId`          char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Headline`        varchar(120) NULL,
                    `Bio`             varchar(1000) NULL,
                    `YearsExperience` int NULL,
                    `Education`       varchar(120) NULL,
                    `Languages`       varchar(120) NULL,
                    `OtherRoles`      varchar(120) NULL,
                    `Visibility`      varchar(12) NOT NULL DEFAULT 'public',
                    `UpdatedAt`       datetime(6) NOT NULL,
                    PRIMARY KEY (`UserId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `CommunityProfileItem` (
                    `CommunityProfileItemId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `UserId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Kind`         varchar(12) NOT NULL,
                    `Category`     varchar(16) NULL,
                    `Title`        varchar(150) NOT NULL,
                    `Organization` varchar(150) NULL,
                    `Place`        varchar(120) NULL,
                    `StartYear`    int NULL,
                    `EndYear`      int NULL,
                    `Description`  varchar(500) NULL,
                    `Visibility`   varchar(12) NOT NULL DEFAULT 'public',
                    `CreatedAt`    datetime(6) NOT NULL,
                    `UpdatedAt`    datetime(6) NOT NULL,
                    PRIMARY KEY (`CommunityProfileItemId`),
                    INDEX `IX_CommunityProfileItem_User` (`UserId`, `Kind`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Quién ve la sección "Logros de mis deportistas" del perfil del entrenador.
            await EnsureColumnAsync("CommunityProfile", "AthletesVisibility", "varchar(12) NOT NULL DEFAULT 'public'", ct);
            await EnsureColumnAsync("FeedComment", "HiddenAt", "datetime(6) NULL", ct);
            await EnsureColumnAsync("FeedComment", "HiddenReason", "varchar(300) NULL", ct);
            await EnsureColumnAsync("FeedComment", "ReportCount", "int NOT NULL DEFAULT 0", ct);
            await EnsureColumnAsync("FeedModerationLog", "FeedCommentId", "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `FeedPostTag` (
                    `FeedPostTagId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FeedPostId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Tag`           varchar(60) NOT NULL,
                    `Display`       varchar(60) NOT NULL,
                    `CreatedAt`     datetime(6) NOT NULL,
                    PRIMARY KEY (`FeedPostTagId`),
                    INDEX `IX_FeedPostTag_Tag` (`Tag`, `CreatedAt`),
                    INDEX `IX_FeedPostTag_Post` (`FeedPostId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `FeedMention` (
                    `FeedMentionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FeedPostId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FeedCommentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `UserId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Name`          varchar(120) NOT NULL,
                    `CreatedAt`     datetime(6) NOT NULL,
                    PRIMARY KEY (`FeedMentionId`),
                    INDEX `IX_FeedMention_Post` (`FeedPostId`),
                    INDEX `IX_FeedMention_User` (`UserId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `FeedSavedPost` (
                    `FeedSavedPostId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `UserId`          char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FeedPostId`      char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CreatedAt`       datetime(6) NOT NULL,
                    PRIMARY KEY (`FeedSavedPostId`),
                    UNIQUE INDEX `UX_FeedSavedPost_UserPost` (`UserId`, `FeedPostId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `FeedCommentReport` (
                    `FeedCommentReportId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FeedCommentId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `FeedPostId`          char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `ReporterId`          char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Reason`              varchar(20) NOT NULL,
                    `Details`             varchar(500) NULL,
                    `Status`              varchar(12) NOT NULL,
                    `ResolvedById`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `ResolvedAt`          datetime(6) NULL,
                    `CreatedAt`           datetime(6) NOT NULL,
                    PRIMARY KEY (`FeedCommentReportId`),
                    INDEX `IX_FeedCommentReport_Status` (`Status`, `CreatedAt`),
                    INDEX `IX_FeedCommentReport_Comment` (`FeedCommentId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await EnsureColumnAsync("BocciaBall", "Brand", "varchar(60) NULL", ct);
            await EnsureColumnAsync("BocciaBall", "Model", "varchar(60) NULL", ct);
            await EnsureColumnAsync("BocciaBall", "Hardness", "varchar(12) NULL", ct);
            await EnsureColumnAsync("BocciaBall", "WeightG", "double NULL", ct);
            await EnsureColumnAsync("BocciaBall", "Cover", "varchar(12) NULL", ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `BocciaBallChange` (
                    `BocciaBallChangeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`          char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `BocciaBallId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Kind`               varchar(10) NOT NULL,
                    `BallName`           varchar(60) NOT NULL,
                    `Color`              varchar(10) NOT NULL,
                    `Detail`             varchar(140) NULL,
                    `ChangedAt`          datetime(6) NOT NULL,
                    PRIMARY KEY (`BocciaBallChangeId`),
                    INDEX `IX_BocciaBallChange_Athlete` (`AthleteId`, `ChangedAt`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Días y franjas en que cada atleta puede entrenar (guía para el entrenador).
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `AthleteAvailability` (
                    `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `DaysJson`  text NOT NULL,
                    `Notes`     varchar(300) NULL,
                    `UpdatedAt` datetime(6) NOT NULL,
                    PRIMARY KEY (`AthleteId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // Invitaciones a equipos enviadas a correos que aún no tienen cuenta.
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `TeamEmailInvitation` (
                    `TeamEmailInvitationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `TeamId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CoachId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Email`         varchar(150) NOT NULL,
                    `Name`          varchar(100) NULL,
                    `Message`       varchar(300) NULL,
                    `Token`         varchar(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
                    `CreatedAt`     datetime(6) NOT NULL,
                    `ExpiresAt`     datetime(6) NOT NULL,
                    `LastSentAt`    datetime(6) NOT NULL,
                    `SentCount`     int NOT NULL DEFAULT 1,
                    `ClaimedAt`     datetime(6) NULL,
                    `ClaimedUserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `CancelledAt`   datetime(6) NULL,
                    PRIMARY KEY (`TeamEmailInvitationId`),
                    UNIQUE INDEX `UX_TeamEmailInvitation_Token` (`Token`),
                    INDEX `IX_TeamEmailInvitation_Email` (`Email`, `ClaimedAt`),
                    INDEX `IX_TeamEmailInvitation_Team` (`TeamId`, `ClaimedAt`),
                    INDEX `IX_TeamEmailInvitation_Coach` (`CoachId`, `LastSentAt`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await EnsureIndexAsync("TeamEmailInvitation", "IX_TeamEmailInvitation_ClaimedUser", "(`ClaimedUserId`)", ct);
            // Invitar entrenadores al equipo (además de deportistas).
            await EnsureColumnAsync("TeamEmailInvitation", "Role", "varchar(10) NOT NULL DEFAULT 'athlete'", ct);
            // Invitaciones pendientes de un equipo (lista del entrenador).
            await EnsureIndexAsync("NotificationMessage", "IX_NotificationMessage_Type_Ref", "(`NotificationTypeId`, `ReferenceId`)", ct);

            // La distancia pasó de metros a centímetros: renombra la columna y convierte lo guardado.
            var hadMeters = await context.Database
                .SqlQueryRaw<int>(
                    "SELECT COUNT(*) AS `Value` FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'BocciaBallCalibration' AND COLUMN_NAME = 'DistanceM'")
                .SingleAsync(ct);
            if (hadMeters > 0)
            {
                await context.Database.ExecuteSqlRawAsync(
                    "ALTER TABLE `BocciaBallCalibration` CHANGE COLUMN `DistanceM` `DistanceCm` double NOT NULL", ct);
                await context.Database.ExecuteSqlRawAsync(
                    "UPDATE `BocciaBallCalibration` SET `DistanceCm` = `DistanceCm` * 100 WHERE `DistanceCm` <= 12.5", ct);
                logger.LogInformation("BocciaBallCalibration: DistanceM (m) → DistanceCm (cm)");
            }

            // Índices para las consultas más frecuentes (agenda, en vivo, racha, evaluaciones).
            // Las claves foráneas ya tienen índice en InnoDB; estos cubren los filtros compuestos.
            await EnsureIndexAsync("TrainingSession", "IX_TrainingSession_Micro_Day", "(`MicrocycleId`, `DayOfWeek`, `Status`)", ct);
            await EnsureIndexAsync("TrainingSession", "IX_TrainingSession_Status_Start", "(`Status`, `StartTime`)", ct);
            await EnsureIndexAsync("Microcycle", "IX_Microcycle_Macro_Dates", "(`MacrocycleId`, `StartDate`, `EndDate`)", ct);
            await EnsureIndexAsync("Macrocycle", "IX_Macrocycle_Athlete", "(`AthleteId`, `StartDate`)", ct);
            await EnsureIndexAsync("Macrocycle", "IX_Macrocycle_Coach", "(`CoachId`)", ct);
            await EnsureIndexAsync("Macrocycle", "IX_Macrocycle_Team", "(`TeamId`)", ct);
            await EnsureIndexAsync("TeamUser", "IX_TeamUser_User_Team", "(`UserId`, `TeamId`, `Status`)", ct);
            await EnsureIndexAsync("SaremasThrow", "IX_SaremasThrow_Eval_Athlete", "(`SaremasEvalId`, `AthleteId`)", ct);
            await EnsureIndexAsync("EvaluationDetailStrength", "IX_EvalDetailStrength_Assess_Athlete", "(`AssessStrengthId`, `AthleteId`)", ct);
            await EnsureIndexAsync("EvaluationDetailDirection", "IX_EvalDetailDirection_Assess_Athlete", "(`AssessDirectionId`, `AthleteId`)", ct);
            await EnsureColumnAsync("SessionPart", "AthleteRpe", "int NULL", ct);
            await EnsureColumnAsync("SessionPart", "RpeAt", "datetime(6) NULL", ct);
            await EnsureColumnAsync("SessionPart", "PhotoEvidence", "varchar(500) NULL", ct);
            // Autoevaluación del atleta y calificación del entrenador de cada bloque (comparación).
            await EnsureColumnAsync("SessionPart", "AthleteScore", "int NULL", ct);
            await EnsureColumnAsync("SessionPart", "CoachRpe", "int NULL", ct);
            await EnsureColumnAsync("SessionPart", "CoachScore", "int NULL", ct);
            await EnsureColumnAsync("SessionPart", "CoachNote", "varchar(500) NULL", ct);
            await EnsureColumnAsync("SessionPart", "CoachRatedAt", "datetime(6) NULL", ct);
            await EnsureColumnAsync("SessionPart", "CoachRatedById", "char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL", ct);
            await EnsureColumnAsync("TrainingSession", "AthleteSatisfaction", "int NULL", ct);
            await EnsureColumnAsync("TrainingSession", "AthleteFeedback", "text NULL", ct);
            await EnsureColumnAsync("TrainingSession", "FeedbackAt", "datetime(6) NULL", ct);
            // Datos personales y deportivos del usuario.
            await EnsureColumnAsync("User", "BirthDate", "datetime(6) NULL", ct);
            await EnsureColumnAsync("User", "Gender", "varchar(10) NULL", ct);
            await EnsureColumnAsync("User", "DocumentType", "varchar(5) NULL", ct);
            await EnsureColumnAsync("User", "Phone", "varchar(30) NULL", ct);
            await EnsureColumnAsync("User", "EmergencyContactName", "varchar(100) NULL", ct);
            await EnsureColumnAsync("User", "EmergencyContactPhone", "varchar(30) NULL", ct);
            await EnsureColumnAsync("User", "DominantHand", "varchar(10) NULL", ct);
            await EnsureColumnAsync("User", "SportAssistant", "varchar(100) NULL", ct);
            await EnsureColumnAsync("User", "Club", "varchar(120) NULL", ct);
            // Tallas y medidas para la implementación deportiva.
            await EnsureColumnAsync("User", "HeightCm", "double NULL", ct);
            await EnsureColumnAsync("User", "WeightKg", "double NULL", ct);
            await EnsureColumnAsync("User", "ShirtSize", "varchar(10) NULL", ct);
            await EnsureColumnAsync("User", "JacketSize", "varchar(10) NULL", ct);
            await EnsureColumnAsync("User", "PantsSize", "varchar(10) NULL", ct);
            await EnsureColumnAsync("User", "ShoeSize", "varchar(6) NULL", ct);
            await EnsureColumnAsync("User", "SizeNotes", "varchar(300) NULL", ct);
            // Tokens de notificaciones push (Firebase Cloud Messaging).
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `UserPushToken` (
                    `UserPushTokenId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `UserId`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Token`      varchar(512) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
                    `Platform`   varchar(10) NOT NULL,
                    `CreatedAt`  datetime(6) NOT NULL,
                    `LastSeenAt` datetime(6) NOT NULL,
                    PRIMARY KEY (`UserPushTokenId`),
                    UNIQUE INDEX `UX_UserPushToken_Token` (`Token`),
                    INDEX `IX_UserPushToken_User` (`UserId`, `LastSeenAt`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            // División política (ISO 3166-1/2 + DIVIPOLA).
            foreach (var table in new[] { "User", "Team" })
            {
                await EnsureColumnAsync(table, "CountryCode", "varchar(2) NULL", ct);
                await EnsureColumnAsync(table, "SubdivisionCode", "varchar(10) NULL", ct);
                await EnsureColumnAsync(table, "MunicipalityCode", "varchar(10) NULL", ct);
                // Antes era varchar(5) (solo DIVIPOLA); los códigos IBGE de Brasil tienen 7 dígitos.
                await WidenColumnAsync(table, "MunicipalityCode", 10, "varchar(10) NULL", ct);
                await EnsureColumnAsync(table, "City", "varchar(100) NULL", ct);
                await EnsureIndexAsync(table, $"IX_{table}_Geo", "(`CountryCode`, `SubdivisionCode`)", ct);
            }
            foreach (var table in new[] { "MacrocycleEvent", "TeamMacrocycleEvent", "AthleteAchievement" })
                await EnsureColumnAsync(table, "PlaceCode", "varchar(10) NULL", ct);
            await EnsureBiomedicalAsync(ct);
            return created;
        }

        /// <summary>
        /// ES: Equipo biomédico de las entidades: rol, cupos, especialidad y alcance del miembro,
        /// autorizaciones del atleta, problemas de salud, notas clínicas, antecedentes y el seguimiento
        /// (zonas de dolor) del cuestionario de bienestar.
        /// </summary>
        private async Task EnsureBiomedicalAsync(CancellationToken ct)
        {
            await context.Database.ExecuteSqlRawAsync(
                "INSERT IGNORE INTO `Rol` (`RolId`, `Description`) VALUES ('00000000-0000-0000-0000-000000000007', 'Equipo biomédico')", ct);
            // Las entidades que ya existían arrancan con 5 cupos; el back office los ajusta.
            await EnsureColumnAsync("Organization", "BiomedSeats", "int NOT NULL DEFAULT 5", ct);
            await EnsureColumnAsync("OrganizationMember", "Specialty", "varchar(12) NULL", ct);
            await EnsureColumnAsync("OrganizationMember", "TeamScopeJson", "text NULL", ct);
            await EnsureColumnAsync("DailyWellness", "FollowUpJson", "text NULL", ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `BiomedConsent` (
                    `BiomedConsentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `OrganizationId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `ProfessionalId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Status`          varchar(10) NOT NULL,
                    `DecidedAt`       datetime(6) NOT NULL,
                    `CreatedAt`       datetime(6) NOT NULL,
                    PRIMARY KEY (`BiomedConsentId`),
                    UNIQUE INDEX `UX_BiomedConsent` (`OrganizationId`, `AthleteId`, `ProfessionalId`),
                    INDEX `IX_BiomedConsent_Professional` (`ProfessionalId`, `Status`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `HealthProblem` (
                    `HealthProblemId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `OrganizationId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`         char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `CreatedById`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Specialty`         varchar(12) NOT NULL,
                    `Kind`              varchar(10) NOT NULL,
                    `Region`            varchar(30) NULL,
                    `Side`              varchar(10) NULL,
                    `Tissue`            varchar(20) NULL,
                    `Mechanism`         varchar(20) NULL,
                    `Diagnosis`         varchar(200) NOT NULL,
                    `Onset`             varchar(10) NOT NULL,
                    `Context`           varchar(12) NOT NULL,
                    `AdaptiveEquipment` tinyint(1) NOT NULL DEFAULT 0,
                    `StartDate`         datetime(6) NOT NULL,
                    `ExpectedReturn`    datetime(6) NULL,
                    `Availability`      varchar(12) NOT NULL,
                    `Restriction`       varchar(300) NULL,
                    `UnavailableSince`  datetime(6) NULL,
                    `TimeLossDays`      int NOT NULL DEFAULT 0,
                    `Status`            varchar(10) NOT NULL,
                    `ClosedAt`          datetime(6) NULL,
                    `ClosedById`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `CreatedAt`         datetime(6) NOT NULL,
                    `UpdatedAt`         datetime(6) NULL,
                    PRIMARY KEY (`HealthProblemId`),
                    INDEX `IX_HealthProblem_Athlete` (`AthleteId`, `Status`),
                    INDEX `IX_HealthProblem_Org` (`OrganizationId`, `Status`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `ClinicalNote` (
                    `ClinicalNoteId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `OrganizationId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AuthorId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Specialty`       varchar(12) NOT NULL,
                    `Type`            varchar(10) NOT NULL,
                    `HealthProblemId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    `Subjective`      text NULL,
                    `Objective`       text NULL,
                    `Plan`            text NULL,
                    `NextControl`     datetime(6) NULL,
                    `Visibility`      varchar(10) NOT NULL,
                    `CreatedAt`       datetime(6) NOT NULL,
                    `UpdatedAt`       datetime(6) NULL,
                    PRIMARY KEY (`ClinicalNoteId`),
                    INDEX `IX_ClinicalNote_Athlete` (`OrganizationId`, `AthleteId`, `CreatedAt`),
                    INDEX `IX_ClinicalNote_Problem` (`HealthProblemId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS `ClinicalBackground` (
                    `ClinicalBackgroundId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `OrganizationId`  char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `AthleteId`       char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `Conditions`      text NULL,
                    `Surgeries`       text NULL,
                    `Allergies`       text NULL,
                    `Medications`     text NULL,
                    `Notes`           text NULL,
                    `UpdatedById`     char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                    `UpdatedAt`       datetime(6) NOT NULL,
                    PRIMARY KEY (`ClinicalBackgroundId`),
                    UNIQUE INDEX `UX_ClinicalBackground` (`OrganizationId`, `AthleteId`)
                ) CHARACTER SET = utf8mb4;
                """, ct);
        }

        private async Task EnsureColumnAsync(string table, string column, string definition, CancellationToken ct)
        {
            var count = await context.Database
                .SqlQueryRaw<int>(
                    "SELECT COUNT(*) AS `Value` FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = {0} AND COLUMN_NAME = {1}",
                    table, column)
                .SingleAsync(ct);
            if (count > 0) return;
            try
            {
                // table/column/definition son constantes de este archivo, no datos del usuario.
#pragma warning disable EF1002
                await context.Database.ExecuteSqlRawAsync($"ALTER TABLE `{table}` ADD COLUMN `{column}` {definition}", ct);
#pragma warning restore EF1002
                logger.LogInformation("Columna {Table}.{Column} creada", table, column);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Una columna que falla no debe impedir crear las demás.
                logger.LogError(ex, "Mantenimiento: no se pudo crear la columna {Table}.{Column}", table, column);
            }
        }

        /// <summary>ES: Amplía una columna de texto si hoy es más corta que <paramref name="length"/>.</summary>
        private async Task WidenColumnAsync(string table, string column, int length, string definition, CancellationToken ct)
        {
            var current = await context.Database
                .SqlQueryRaw<long>(
                    "SELECT CAST(COALESCE(MAX(CHARACTER_MAXIMUM_LENGTH), 0) AS SIGNED) AS `Value` FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = {0} AND COLUMN_NAME = {1}",
                    table, column)
                .SingleAsync(ct);
            if (current == 0 || current >= length) return;
#pragma warning disable EF1002
            await context.Database.ExecuteSqlRawAsync($"ALTER TABLE `{table}` MODIFY COLUMN `{column}` {definition}", ct);
#pragma warning restore EF1002
            logger.LogInformation("Columna {Table}.{Column} ampliada a {Length}", table, column, length);
        }

        private async Task EnsureIndexAsync(string table, string index, string columns, CancellationToken ct)
        {
            var count = await context.Database
                .SqlQueryRaw<int>(
                    "SELECT COUNT(*) AS `Value` FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = {0} AND INDEX_NAME = {1}",
                    table, index)
                .SingleAsync(ct);
            if (count > 0) return;
            try
            {
#pragma warning disable EF1002
                await context.Database.ExecuteSqlRawAsync($"CREATE INDEX `{index}` ON `{table}` {columns}", ct);
#pragma warning restore EF1002
                logger.LogInformation("Índice {Table}.{Index} creado", table, index);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Un índice que falla (p. ej. tabla bloqueada) no debe impedir el resto del mantenimiento.
                logger.LogError(ex, "Mantenimiento: no se pudo crear el índice {Table}.{Index}", table, index);
            }
        }

        // ── División política ─────────────────────────────────────────────

        /// <summary>
        /// ES: Asigna códigos del catálogo a usuarios y equipos que solo tienen el país/región en
        /// texto ("Colombia" → CO, "Córdoba" → CO-COR). Lo que no se reconoce queda como texto.
        /// Solo toca filas sin CountryCode, así que es idempotente.
        /// </summary>
        private async Task BackfillGeoAsync(CancellationToken ct)
        {
            var geo = BocciaCoaching.Services.Geo.GeoCatalog.Current;
            if (geo == null) return;

            var users = await context.Users
                .Where(u => u.CountryCode == null && u.Country != null && u.Country != "")
                .ToListAsync(ct);
            foreach (var u in users)
            {
                var (place, _) = geo.Normalize(null, null, null, null, countryText: u.Country);
                if (place.CountryCode == null) continue;
                u.CountryCode = place.CountryCode;
                u.Country = place.CountryName;
            }

            var teams = await context.Teams
                .Where(t => t.CountryCode == null && ((t.Country != null && t.Country != "") || (t.Region != null && t.Region != "")))
                .ToListAsync(ct);
            foreach (var t in teams)
            {
                // Equipos sin país pero con una región de Colombia ("Córdoba").
                var noCountry = string.IsNullOrWhiteSpace(t.Country);
                var (place, _) = geo.Normalize(null, null, null, null, noCountry ? "CO" : t.Country, t.Region);
                if (place.CountryCode == null || (noCountry && place.SubdivisionCode == null)) continue;
                t.CountryCode = place.CountryCode;
                t.SubdivisionCode = place.SubdivisionCode;
                t.Country = place.CountryName;
                if (place.SubdivisionName != null) t.Region = place.SubdivisionName;
            }

            var changed = await context.SaveChangesAsync(ct);
            if (changed > 0)
                logger.LogInformation("División política: {Users} usuarios y {Teams} equipos revisados, {Changed} actualizados",
                    users.Count, teams.Count, changed);
        }

        /// <summary>
        /// ES: El registro desde la app guardaba el documento como un Guid en ceros y no guardaba la fecha de
        /// creación. Quita ese documento y recupera la fecha solo de datos escritos en el mismo registro: la
        /// aceptación de términos o la suscripción inicial. Sin ellos queda vacía, no se inventa. Idempotente.
        /// </summary>
        public async Task FixRegistrationDataAsync(CancellationToken ct = default)
        {
            var emptyDni = Guid.Empty.ToString();
            var users = await context.Users
                .Where(u => u.Dni == emptyDni || u.CreatedAt == DateTime.MinValue)
                .ToListAsync(ct);
            foreach (var u in users)
            {
                if (u.Dni == emptyDni) u.Dni = null;
                if (u.CreatedAt != DateTime.MinValue) continue;
                var registered = u.TermsAcceptedAt ?? await context.Subscriptions
                    .Where(s => s.UserId == u.UserId && s.Notes == DefaultPlanAssigner.Note)
                    .OrderBy(s => s.CreatedAt).Select(s => (DateTime?)s.CreatedAt).FirstOrDefaultAsync(ct);
                if (registered is { } date) u.CreatedAt = date;
            }
            var changed = await context.SaveChangesAsync(ct);
            if (changed > 0) logger.LogInformation("Registro de usuarios: {Changed} cuentas corregidas", changed);
        }

        // ── Nombres y apellidos ───────────────────────────────────────────

        /// <summary>
        /// ES: Cuentas creadas cuando el registro guardaba el nombre completo en FirstName: lo separa en
        /// nombres y apellidos con las mismas reglas del registro (<see cref="BocciaCoaching.Utils.PersonName"/>).
        /// Solo toca cuentas sin apellido y con más de una palabra en el nombre, así que es idempotente.
        /// </summary>
        private async Task SplitLegacyNamesAsync(CancellationToken ct)
        {
            try
            {
                var users = await context.Users
                    .Where(u => u.DeletedAt == null && (u.LastName == null || u.LastName == "") &&
                                u.FirstName != null && u.FirstName.Trim().Contains(" "))
                    .ToListAsync(ct);
                var changed = 0;
                foreach (var u in users)
                {
                    var (first, last) = BocciaCoaching.Utils.PersonName.Split(u.FirstName);
                    if (string.IsNullOrEmpty(first) || string.IsNullOrEmpty(last)) continue;
                    u.FirstName = first;
                    u.LastName = last;
                    changed++;
                }
                if (changed == 0) return;
                await context.SaveChangesAsync(ct);
                logger.LogInformation("Nombres: {Count} cuentas separadas en nombres y apellidos", changed);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "No se pudieron separar los nombres de las cuentas anteriores");
            }
        }

        private Task<int> BackfillAthletesAsync(CancellationToken ct) =>
            context.Database.ExecuteSqlRawAsync("""
                INSERT INTO `AthletesToEvaluated` (`AthletesToEvaluatedId`, `CoachId`, `AthleteId`, `AssessStrengthId`)
                SELECT UUID(), a.`CoachId`, d.`AthleteId`, d.`AssessStrengthId`
                FROM (SELECT DISTINCT `AssessStrengthId`, `AthleteId` FROM `EvaluationDetailStrength`) d
                JOIN `AssessStrength` a ON a.`AssessStrengthId` = d.`AssessStrengthId`
                WHERE NOT EXISTS (
                    SELECT 1 FROM `AthletesToEvaluated` x
                    WHERE x.`AssessStrengthId` = d.`AssessStrengthId` AND x.`AthleteId` = d.`AthleteId`)
                """, ct);

        private Task<int> FillDirectionDeviationsAsync(CancellationToken ct) =>
            context.EvaluationDetailDirections
                .Where(d => !d.DeviatedLeft && !d.DeviatedRight && d.ScoreObtained != null
                            && d.ScoreObtained < 5 && d.CoordinateX > 0)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.DeviatedLeft, d => d.CoordinateX < 50)
                    .SetProperty(d => d.DeviatedRight, d => d.CoordinateX >= 50), ct);

        // ── Fuerza ────────────────────────────────────────────────────────

        private async Task RecalculateStrengthAsync(StatisticsMaintenanceResult result, CancellationToken ct)
        {
            var details = await (
                from d in context.EvaluationDetailStrengths.AsNoTracking()
                join a in context.AssessStrengths.AsNoTracking() on d.AssessStrengthId equals a.AssessStrengthId
                where !CancelledStates.Contains(a.State!)
                select new { d.AssessStrengthId, d.AthleteId, d.ThrowOrder, d.Hand, d.TargetDistance, d.ScoreObtained })
                .ToListAsync(ct);

            var stats = await context.StrengthStatistics.ToListAsync(ct);
            var statsByKey = stats.ToLookup(s => (s.AssessStrengthId, s.AthleteId));

            foreach (var g in details.GroupBy(d => (d.AssessStrengthId, d.AthleteId)))
            {
                // Un lanzamiento por número de orden y mano (el último registrado si se corrigió).
                var throws = g.GroupBy(d => (d.ThrowOrder, d.Hand)).Select(x => x.Last())
                    .Select(d => (d.TargetDistance, d.ScoreObtained)).ToList();

                var existing = statsByKey[g.Key].ToList();
                if (existing.Count == 0)
                {
                    if (throws.Count < StrengthStatsCalculator.TotalThrows) continue;
                    var created = new StrengthStatistics { AssessStrengthId = g.Key.AssessStrengthId, AthleteId = g.Key.AthleteId };
                    StrengthStatsCalculator.Fill(created, throws);
                    context.StrengthStatistics.Add(created);
                    result.StrengthCreated++;
                    continue;
                }

                var fresh = new StrengthStatistics();
                StrengthStatsCalculator.Fill(fresh, throws);
                foreach (var s in existing)
                {
                    if (Same(s, fresh)) continue;
                    StrengthStatsCalculator.Fill(s, throws);
                    result.StrengthUpdated++;
                }
            }
            await context.SaveChangesAsync(ct);
        }

        private static bool Same(StrengthStatistics a, StrengthStatistics b) =>
            a.EffectivenessPercentage.Equals(b.EffectivenessPercentage) && a.AccuracyPercentage.Equals(b.AccuracyPercentage)
            && a.EffectiveThrow == b.EffectiveThrow && a.FailedThrow == b.FailedThrow
            && a.ShortEffectivenessPercentage.Equals(b.ShortEffectivenessPercentage)
            && a.MediumEffectivenessPercentage.Equals(b.MediumEffectivenessPercentage)
            && a.LongEffectivenessPercentage.Equals(b.LongEffectivenessPercentage)
            && a.ShortAccuracyPercentage.Equals(b.ShortAccuracyPercentage)
            && a.MediumAccuracyPercentage.Equals(b.MediumAccuracyPercentage)
            && a.LongAccuracyPercentage.Equals(b.LongAccuracyPercentage);

        // ── Dirección ─────────────────────────────────────────────────────

        private async Task RecalculateDirectionAsync(StatisticsMaintenanceResult result, CancellationToken ct)
        {
            var details = await (
                from d in context.EvaluationDetailDirections.AsNoTracking()
                join a in context.AssessDirections.AsNoTracking() on d.AssessDirectionId equals a.AssessDirectionId
                where !CancelledStates.Contains(a.State!)
                select new { d.AssessDirectionId, d.AthleteId, d.ThrowOrder, d.Hand, d.TargetDistance, d.ScoreObtained, d.DeviatedLeft, d.DeviatedRight })
                .ToListAsync(ct);

            var stats = await context.DirectionStatistics.ToListAsync(ct);
            var statsByKey = stats.ToLookup(s => (s.AssessDirectionId, s.AthleteId));

            foreach (var g in details.GroupBy(d => (d.AssessDirectionId, d.AthleteId)))
            {
                var list = g.GroupBy(d => (d.ThrowOrder, d.Hand)).Select(x => x.Last()).ToList();
                var throws = list.Select(d => (d.TargetDistance, d.ScoreObtained)).ToList();

                void Fill(DirectionStatistics s)
                {
                    StrengthStatsCalculator.Fill(s, throws);
                    var total = Math.Max(list.Count, 1);
                    s.TotalDeviatedLeft = list.Count(d => d.DeviatedLeft);
                    s.TotalDeviatedRight = list.Count(d => d.DeviatedRight);
                    s.DeviatedLeftPercentage = StrengthStatsCalculator.Percent(s.TotalDeviatedLeft, total);
                    s.DeviatedRightPercentage = StrengthStatsCalculator.Percent(s.TotalDeviatedRight, total);
                    s.ShortDeviatedLeft = list.Count(d => StrengthStatsCalculator.IsShort(d.TargetDistance) && d.DeviatedLeft);
                    s.ShortDeviatedRight = list.Count(d => StrengthStatsCalculator.IsShort(d.TargetDistance) && d.DeviatedRight);
                    s.MediumDeviatedLeft = list.Count(d => StrengthStatsCalculator.IsMedium(d.TargetDistance) && d.DeviatedLeft);
                    s.MediumDeviatedRight = list.Count(d => StrengthStatsCalculator.IsMedium(d.TargetDistance) && d.DeviatedRight);
                    s.LongDeviatedLeft = list.Count(d => StrengthStatsCalculator.IsLong(d.TargetDistance) && d.DeviatedLeft);
                    s.LongDeviatedRight = list.Count(d => StrengthStatsCalculator.IsLong(d.TargetDistance) && d.DeviatedRight);
                }

                var existing = statsByKey[g.Key].ToList();
                if (existing.Count == 0)
                {
                    if (throws.Count < StrengthStatsCalculator.TotalThrows) continue;
                    var created = new DirectionStatistics { AssessDirectionId = g.Key.AssessDirectionId, AthleteId = g.Key.AthleteId };
                    Fill(created);
                    context.DirectionStatistics.Add(created);
                    result.DirectionCreated++;
                    continue;
                }

                foreach (var s in existing)
                {
                    var before = (s.EffectivenessPercentage, s.AccuracyPercentage, s.TotalDeviatedLeft, s.TotalDeviatedRight, s.LongEffectivenessPercentage);
                    Fill(s);
                    if (before != (s.EffectivenessPercentage, s.AccuracyPercentage, s.TotalDeviatedLeft, s.TotalDeviatedRight, s.LongEffectivenessPercentage))
                        result.DirectionUpdated++;
                }
            }
            await context.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// ES: Ejecuta <see cref="StatisticsMaintenanceService"/> una vez al iniciar la API (en segundo
    /// plano, sin retrasar el arranque). Se desactiva con
    /// <c>Maintenance:RecalculateStatisticsOnStartup = false</c>.
    /// </summary>
    public sealed class StatisticsMaintenanceHostedService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<StatisticsMaintenanceHostedService> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // 1. Esquema (tablas, columnas, índices): siempre, y lo antes posible, porque las consultas
            //    nuevas dependen de él. Se reintenta si la base de datos aún no responde.
            for (var attempt = 1; attempt <= 3 && !stoppingToken.IsCancellationRequested; attempt++)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(attempt == 1 ? 1 : 15), stoppingToken);
                    using var scope = scopeFactory.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<IStatisticsMaintenanceService>().EnsureSchemaAsync(stoppingToken);
                    logger.LogInformation("Mantenimiento: esquema verificado (intento {Attempt}).", attempt);
                    break;
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Mantenimiento: no se pudo verificar el esquema (intento {Attempt} de 3).", attempt);
                }
            }

            // 2. Recalcular estadísticas: opcional (Maintenance:RecalculateStatisticsOnStartup).
            if (!configuration.GetValue("Maintenance:RecalculateStatisticsOnStartup", true))
                return;

            try
            {
                using var scope = scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IStatisticsMaintenanceService>();
                await service.RunAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // La API se está deteniendo.
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "No se pudo ejecutar el mantenimiento de estadísticas al iniciar.");
            }
        }
    }
}
