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

-- Notificaciones (bandeja v1)
ALTER TABLE `NotificationMessage` ADD COLUMN `Title` varchar(150) NULL,
                                  ADD COLUMN `Kind` varchar(30) NULL,
                                  ADD COLUMN `CreatedAt` datetime(6) NULL,
                                  ADD COLUMN `ReadAt` datetime(6) NULL,
                                  ADD COLUMN `HiddenAt` datetime(6) NULL;
CREATE INDEX `IX_NotificationMessage_Receiver_Inbox` ON `NotificationMessage` (`ReceiverId`, `HiddenAt`, `ReadAt`, `CreatedAt`);
INSERT IGNORE INTO `NotificationType` (`NotificationTypeId`, `Name`, `Description`, `Status`, `CreatedAt`) VALUES
('00000000-0000-0000-0000-0000000000B3', 'Entrenamiento', 'Sesiones programadas, canceladas o pendientes', 1, '2026-12-04'),
('00000000-0000-0000-0000-0000000000B4', 'Evaluación', 'Evaluaciones asignadas o terminadas', 1, '2026-12-04'),
('00000000-0000-0000-0000-0000000000B5', 'Retroalimentación', 'El atleta terminó su sesión y dejó su retroalimentación', 1, '2026-12-04'),
('00000000-0000-0000-0000-0000000000B6', 'Planificación', 'Macrociclos y microciclos asignados o actualizados', 1, '2026-12-04'),
('00000000-0000-0000-0000-0000000000B7', 'Equipo', 'Respuestas a invitaciones y cambios del equipo', 1, '2026-12-04');

-- Entrenamiento teórico (las tablas completas las crea la API al arrancar)
ALTER TABLE `SessionPart` ADD COLUMN `QuizId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL;
