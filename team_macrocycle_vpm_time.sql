-- Macrociclo general del equipo, nivel de eventos y prueba de tiempo (VPM).
-- La API crea todo esto sola al arrancar (StatisticsMaintenanceService). Este script es por si
-- prefieres aplicarlo a mano; si una columna ya existe, ignora el error "Duplicate column name".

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

ALTER TABLE `MacrocycleEvent` ADD COLUMN `TeamEventId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL;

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

ALTER TABLE `AthleteVpm` ADD COLUMN `SecondsPerBall`    double NULL;
ALTER TABLE `AthleteVpm` ADD COLUMN `SessionMinutes`    int NULL;
ALTER TABLE `AthleteVpm` ADD COLUMN `PhysicalMinutes`   int NULL;
ALTER TABLE `AthleteVpm` ADD COLUMN `TheoryMinutes`     int NULL;
ALTER TABLE `AthleteVpm` ADD COLUMN `PsychologyMinutes` int NULL;
ALTER TABLE `AthleteVpm` ADD COLUMN `VpmSource`         varchar(10) NULL;
