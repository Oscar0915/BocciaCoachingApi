-- Porcentajes de entrenamiento por tipo de mesociclo definidos por cada entrenador.
-- La API también crea la tabla al iniciar (StatisticsMaintenanceService).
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
