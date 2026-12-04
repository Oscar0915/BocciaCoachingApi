-- Sesión de entrenamiento: reglas del equipo, aciertos, ubicación y retroalimentación.
-- (La API también lo crea sola al arrancar; este script es opcional.)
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

ALTER TABLE `SessionSection`  ADD COLUMN `Hits` int NULL;
ALTER TABLE `TrainingSession` ADD COLUMN `StartLatitude` double NULL,
                              ADD COLUMN `StartLongitude` double NULL,
                              ADD COLUMN `StartDistanceMeters` double NULL,
                              ADD COLUMN `AthleteRpe` int NULL,
                              ADD COLUMN `AthleteSatisfaction` int NULL,
                              ADD COLUMN `AthleteFeedback` text NULL,
                              ADD COLUMN `FeedbackAt` datetime(6) NULL;
ALTER TABLE `SessionSection` ADD COLUMN `Meters` double NULL;
