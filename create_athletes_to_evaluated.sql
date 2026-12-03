-- =============================================================================
-- Tabla de atletas inscritos en las evaluaciones de fuerza (AthletesToEvaluated)
-- =============================================================================
-- La base de datos u722582918_desarrollo no tiene esta tabla (error
-- "Table 'u722582918_desarrollo.AthletesToEvaluated' doesn't exist"). La crea la
-- migración EF 20260804044159_InitialGuidMigration, pero esa base se armó con
-- scripts y quedó por fuera.
--
-- Sin ella, en la app falla en silencio el registro de atletas de la prueba de
-- fuerza (AgregarAtletaAEvaluacion responde "Error al agregar al atleta") y la
-- evaluación activa vuelve sin atletas; en el back office fallaban los
-- indicadores.
--
-- Es idempotente: se puede ejecutar más de una vez.
-- =============================================================================

CREATE TABLE IF NOT EXISTS `AthletesToEvaluated` (
    `AthletesToEvaluatedId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    `CoachId`               char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    `AthleteId`             char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    `AssessStrengthId`      char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    CONSTRAINT `PK_AthletesToEvaluated` PRIMARY KEY (`AthletesToEvaluatedId`),
    INDEX `IX_AthletesToEvaluated_AssessStrengthId` (`AssessStrengthId`),
    INDEX `IX_AthletesToEvaluated_AthleteId` (`AthleteId`),
    INDEX `IX_AthletesToEvaluated_CoachId` (`CoachId`),
    CONSTRAINT `FK_AthletesToEvaluated_AssessStrength_AssessStrengthId`
        FOREIGN KEY (`AssessStrengthId`) REFERENCES `AssessStrength` (`AssessStrengthId`) ON DELETE CASCADE,
    CONSTRAINT `FK_AthletesToEvaluated_User_AthleteId`
        FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE,
    CONSTRAINT `FK_AthletesToEvaluated_User_CoachId`
        FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET = utf8mb4;

-- Recupera los atletas de las evaluaciones que ya tienen lanzamientos registrados.
INSERT INTO `AthletesToEvaluated` (`AthletesToEvaluatedId`, `CoachId`, `AthleteId`, `AssessStrengthId`)
SELECT UUID(), a.`CoachId`, d.`AthleteId`, d.`AssessStrengthId`
FROM (SELECT DISTINCT `AssessStrengthId`, `AthleteId` FROM `EvaluationDetailStrength`) d
JOIN `AssessStrength` a ON a.`AssessStrengthId` = d.`AssessStrengthId`
WHERE NOT EXISTS (
    SELECT 1 FROM `AthletesToEvaluated` x
    WHERE x.`AssessStrengthId` = d.`AssessStrengthId` AND x.`AthleteId` = d.`AthleteId`
);

-- Verificación: ¿falta alguna otra tabla del modelo? (debe devolver 0 filas)
SELECT t.name AS tabla_faltante
FROM (
    SELECT 'AthletesToEvaluated' AS name UNION ALL SELECT 'AthletesToEvaluatedDirection'
    UNION ALL SELECT 'EvaluationDetailStrength' UNION ALL SELECT 'EvaluationDetailDirection'
    UNION ALL SELECT 'StrengthStatistics' UNION ALL SELECT 'DirectionStatistics'
    UNION ALL SELECT 'SaremasEvaluation' UNION ALL SELECT 'SaremasAthleteEvaluation' UNION ALL SELECT 'SaremasThrow'
    UNION ALL SELECT 'Macrocycle' UNION ALL SELECT 'TrainingSession' UNION ALL SELECT 'DailyWellness'
    UNION ALL SELECT 'TeamUser' UNION ALL SELECT 'Team'
) t
LEFT JOIN information_schema.TABLES s
       ON s.TABLE_SCHEMA = DATABASE() AND s.TABLE_NAME = t.name
WHERE s.TABLE_NAME IS NULL;
