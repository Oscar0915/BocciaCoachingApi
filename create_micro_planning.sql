-- Planificación de microciclos (VPM por atleta y plantillas del entrenador).
-- La API también las crea al iniciar (StatisticsMaintenanceService); este script es opcional.
CREATE TABLE IF NOT EXISTS `AthleteVpm` (
    `AthleteId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    `BaseVpm`     int NOT NULL,
    `UpdatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
    `UpdatedAt`   datetime(6) NOT NULL,
    PRIMARY KEY (`AthleteId`)
) CHARACTER SET = utf8mb4;

CREATE TABLE IF NOT EXISTS `CoachMicroTemplate` (
    `CoachMicroTemplateId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    `CoachId`   char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    `TypeKey`   varchar(30) NOT NULL,
    `Json`      longtext NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`CoachMicroTemplateId`),
    UNIQUE INDEX `IX_CoachMicroTemplate_Coach_Type` (`CoachId`, `TypeKey`)
) CHARACTER SET = utf8mb4;

-- Nombres de componentes técnicos y ejercicios editados por el administrador (back office).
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
