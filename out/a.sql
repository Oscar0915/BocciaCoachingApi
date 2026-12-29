/*M!999999\- enable the sandbox mode */ 
/*!40103 SET @OLD_TIME_ZONE=@@TIME_ZONE */;
/*!40103 SET TIME_ZONE='+00:00' */;
/*!40014 SET @OLD_UNIQUE_CHECKS=@@UNIQUE_CHECKS, UNIQUE_CHECKS=0 */;
/*!40014 SET @OLD_FOREIGN_KEY_CHECKS=@@FOREIGN_KEY_CHECKS, FOREIGN_KEY_CHECKS=0 */;
/*!40101 SET @OLD_SQL_MODE=@@SQL_MODE, SQL_MODE='NO_AUTO_VALUE_ON_ZERO' */;
/*!40111 SET @OLD_SQL_NOTES=@@SQL_NOTES, SQL_NOTES=0 */;
DROP TABLE IF EXISTS `Achievement`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Achievement` (
  `AchievementId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Status` tinyint(1) DEFAULT NULL,
  `Ranked` int(11) NOT NULL,
  `EventId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`AchievementId`),
  KEY `IX_Achievement_EventId` (`EventId`),
  CONSTRAINT `FK_Achievement_Event_EventId` FOREIGN KEY (`EventId`) REFERENCES `Event` (`EventId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `AssessDirection`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `AssessDirection` (
  `AssessDirectionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `EvaluationDate` datetime(6) NOT NULL,
  `Description` longtext DEFAULT NULL,
  `State` longtext DEFAULT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`AssessDirectionId`),
  KEY `IX_AssessDirection_CoachId` (`CoachId`),
  KEY `IX_AssessDirection_TeamId` (`TeamId`),
  CONSTRAINT `FK_AssessDirection_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
  CONSTRAINT `FK_AssessDirection_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `AssessStrength`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `AssessStrength` (
  `AssessStrengthId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `EvaluationDate` datetime(6) NOT NULL,
  `Description` longtext DEFAULT NULL,
  `State` longtext DEFAULT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`AssessStrengthId`),
  KEY `IX_AssessStrength_CoachId` (`CoachId`),
  KEY `IX_AssessStrength_TeamId` (`TeamId`),
  CONSTRAINT `FK_AssessStrength_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
  CONSTRAINT `FK_AssessStrength_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `AthletesToEvaluated`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `AthletesToEvaluated` (
  `AthletesToEvaluatedId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AssessStrengthId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  PRIMARY KEY (`AthletesToEvaluatedId`),
  KEY `IX_AthletesToEvaluated_AssessStrengthId` (`AssessStrengthId`),
  KEY `IX_AthletesToEvaluated_AthleteId` (`AthleteId`),
  KEY `IX_AthletesToEvaluated_CoachId` (`CoachId`),
  CONSTRAINT `FK_AthletesToEvaluated_AssessStrength_AssessStrengthId` FOREIGN KEY (`AssessStrengthId`) REFERENCES `AssessStrength` (`AssessStrengthId`) ON DELETE CASCADE,
  CONSTRAINT `FK_AthletesToEvaluated_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE,
  CONSTRAINT `FK_AthletesToEvaluated_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `AthletesToEvaluatedDirection`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `AthletesToEvaluatedDirection` (
  `AthletesToEvaluatedDirectionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AssessDirectionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  PRIMARY KEY (`AthletesToEvaluatedDirectionId`),
  KEY `IX_AthletesToEvaluatedDirection_AssessDirectionId` (`AssessDirectionId`),
  KEY `IX_AthletesToEvaluatedDirection_AthleteId` (`AthleteId`),
  KEY `IX_AthletesToEvaluatedDirection_CoachId` (`CoachId`),
  CONSTRAINT `FK_AthletesToEvaluatedDirection_AssessDirection_AssessDirection~` FOREIGN KEY (`AssessDirectionId`) REFERENCES `AssessDirection` (`AssessDirectionId`) ON DELETE CASCADE,
  CONSTRAINT `FK_AthletesToEvaluatedDirection_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE,
  CONSTRAINT `FK_AthletesToEvaluatedDirection_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `CaseSequence`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `CaseSequence` (
  `Prefix` varchar(10) NOT NULL,
  `Year` int(11) NOT NULL,
  `LastValue` int(11) NOT NULL,
  PRIMARY KEY (`Prefix`,`Year`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `CoachMicrocycleTypeDistribution`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `CoachMicrocycleTypeDistribution` (
  `CoachMicrocycleTypeDistributionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MicrocycleTypeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FisicaGeneral` double NOT NULL,
  `FisicaEspecial` double NOT NULL,
  `Tecnica` double NOT NULL,
  `Tactica` double NOT NULL,
  `Teorica` double NOT NULL,
  `Psicologica` double NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`CoachMicrocycleTypeDistributionId`),
  KEY `IX_CoachMicrocycleTypeDistribution_CoachId` (`CoachId`),
  KEY `IX_CoachMicrocycleTypeDistribution_MicrocycleTypeId` (`MicrocycleTypeId`),
  CONSTRAINT `FK_CoachMicrocycleTypeDistribution_MicrocycleType_MicrocycleTyp~` FOREIGN KEY (`MicrocycleTypeId`) REFERENCES `MicrocycleType` (`MicrocycleTypeId`) ON DELETE CASCADE,
  CONSTRAINT `FK_CoachMicrocycleTypeDistribution_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `DailyWellness`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `DailyWellness` (
  `DailyWellnessId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `AssessmentDate` datetime(6) NOT NULL,
  `Sleep` int(11) NOT NULL,
  `Stress` int(11) NOT NULL,
  `Fatigue` int(11) NOT NULL,
  `MusclePain` int(11) NOT NULL,
  `TotalScore` int(11) NOT NULL,
  `AverageScore` double NOT NULL,
  `Observations` longtext DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  `Mood` int(11) NOT NULL DEFAULT 0,
  `ReadinessLevel` varchar(10) DEFAULT NULL,
  `ScaleVersion` int(11) NOT NULL DEFAULT 1,
  `VetoApplied` tinyint(1) NOT NULL DEFAULT 0,
  PRIMARY KEY (`DailyWellnessId`),
  UNIQUE KEY `IX_DailyWellness_AthleteId_AssessmentDate` (`AthleteId`,`AssessmentDate`),
  KEY `IX_DailyWellness_TeamId` (`TeamId`),
  CONSTRAINT `FK_DailyWellness_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE SET NULL,
  CONSTRAINT `FK_DailyWellness_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `DirectionStatistics`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `DirectionStatistics` (
  `DirectionStatisticsId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `EffectivenessPercentage` double NOT NULL,
  `AccuracyPercentage` double NOT NULL,
  `EffectiveThrow` int(11) NOT NULL,
  `FailedThrow` int(11) NOT NULL,
  `ShortThrow` int(11) NOT NULL,
  `MediumThrow` int(11) NOT NULL,
  `LongThrow` double NOT NULL,
  `ShortEffectivenessPercentage` double NOT NULL,
  `MediumEffectivenessPercentage` double NOT NULL,
  `LongEffectivenessPercentage` double NOT NULL,
  `ShortThrowAccuracy` int(11) NOT NULL,
  `MediumThrowAccuracy` int(11) NOT NULL,
  `LongThrowAccuracy` int(11) NOT NULL,
  `ShortAccuracyPercentage` double NOT NULL,
  `MediumAccuracyPercentage` double NOT NULL,
  `LongAccuracyPercentage` double NOT NULL,
  `TotalDeviatedRight` int(11) NOT NULL,
  `TotalDeviatedLeft` int(11) NOT NULL,
  `DeviatedRightPercentage` double NOT NULL,
  `DeviatedLeftPercentage` double NOT NULL,
  `ShortDeviatedRight` int(11) NOT NULL,
  `ShortDeviatedLeft` int(11) NOT NULL,
  `MediumDeviatedRight` int(11) NOT NULL,
  `MediumDeviatedLeft` int(11) NOT NULL,
  `LongDeviatedRight` int(11) NOT NULL,
  `LongDeviatedLeft` int(11) NOT NULL,
  `AssessDirectionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  PRIMARY KEY (`DirectionStatisticsId`),
  KEY `IX_DirectionStatistics_AssessDirectionId` (`AssessDirectionId`),
  KEY `IX_DirectionStatistics_AthleteId` (`AthleteId`),
  CONSTRAINT `FK_DirectionStatistics_AssessDirection_AssessDirectionId` FOREIGN KEY (`AssessDirectionId`) REFERENCES `AssessDirection` (`AssessDirectionId`) ON DELETE CASCADE,
  CONSTRAINT `FK_DirectionStatistics_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `EvaluationDetailDirection`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `EvaluationDetailDirection` (
  `EvaluationDetailDirectionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `BoxNumber` int(11) NOT NULL,
  `ThrowOrder` int(11) NOT NULL,
  `TargetDistance` decimal(65,30) DEFAULT NULL,
  `ScoreObtained` decimal(65,30) DEFAULT NULL,
  `Observations` longtext DEFAULT NULL,
  `Status` tinyint(1) NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AssessDirectionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  `CoordinateX` double NOT NULL,
  `CoordinateY` double NOT NULL,
  `DeviatedRight` tinyint(1) NOT NULL,
  `DeviatedLeft` tinyint(1) NOT NULL,
  `IsStrength` tinyint(1) NOT NULL,
  `IsCadence` tinyint(1) NOT NULL,
  `IsDirection` tinyint(1) NOT NULL,
  `IsTrajectory` tinyint(1) NOT NULL,
  PRIMARY KEY (`EvaluationDetailDirectionId`),
  KEY `IX_EvaluationDetailDirection_AssessDirectionId` (`AssessDirectionId`),
  KEY `IX_EvaluationDetailDirection_AthleteId` (`AthleteId`),
  CONSTRAINT `FK_EvaluationDetailDirection_AssessDirection_AssessDirectionId` FOREIGN KEY (`AssessDirectionId`) REFERENCES `AssessDirection` (`AssessDirectionId`) ON DELETE CASCADE,
  CONSTRAINT `FK_EvaluationDetailDirection_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `EvaluationDetailStrength`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `EvaluationDetailStrength` (
  `EvaluationDetailStrengthId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `BoxNumber` int(11) NOT NULL,
  `ThrowOrder` int(11) NOT NULL,
  `TargetDistance` decimal(65,30) DEFAULT NULL,
  `ScoreObtained` decimal(65,30) DEFAULT NULL,
  `Observations` longtext DEFAULT NULL,
  `Status` tinyint(1) NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AssessStrengthId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  `CoordinateX` double NOT NULL,
  `CoordinateY` double NOT NULL,
  `IsStrength` tinyint(1) NOT NULL,
  `IsCadence` tinyint(1) NOT NULL,
  `IsDirection` tinyint(1) NOT NULL,
  `IsTrajectory` tinyint(1) NOT NULL,
  PRIMARY KEY (`EvaluationDetailStrengthId`),
  KEY `IX_EvaluationDetailStrength_AssessStrengthId` (`AssessStrengthId`),
  KEY `IX_EvaluationDetailStrength_AthleteId` (`AthleteId`),
  CONSTRAINT `FK_EvaluationDetailStrength_AssessStrength_AssessStrengthId` FOREIGN KEY (`AssessStrengthId`) REFERENCES `AssessStrength` (`AssessStrengthId`) ON DELETE CASCADE,
  CONSTRAINT `FK_EvaluationDetailStrength_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `Event`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Event` (
  `EventId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `NameEvent` longtext DEFAULT NULL,
  `DescriptionEvent` longtext DEFAULT NULL,
  `Location` longtext DEFAULT NULL,
  `Country` longtext DEFAULT NULL,
  `EndDate` datetime(6) NOT NULL,
  `StartDate` datetime(6) NOT NULL,
  `Status` tinyint(1) DEFAULT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `LevelEventId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`EventId`),
  KEY `IX_Event_LevelEventId` (`LevelEventId`),
  KEY `IX_Event_UserId` (`UserId`),
  CONSTRAINT `FK_Event_LevelEvent_LevelEventId` FOREIGN KEY (`LevelEventId`) REFERENCES `LevelEvent` (`LevelEventId`) ON DELETE CASCADE,
  CONSTRAINT `FK_Event_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `LevelEvent`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `LevelEvent` (
  `LevelEventId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `NameLevel` longtext DEFAULT NULL,
  `Description` longtext DEFAULT NULL,
  `Status` tinyint(1) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`LevelEventId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `LogError`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `LogError` (
  `LogErrorId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ModuleErrorId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Location` longtext NOT NULL,
  `ErrorMessage` longtext NOT NULL,
  PRIMARY KEY (`LogErrorId`),
  KEY `IX_LogError_ModuleErrorId` (`ModuleErrorId`),
  CONSTRAINT `FK_LogError_ModuleError_ModuleErrorId` FOREIGN KEY (`ModuleErrorId`) REFERENCES `ModuleError` (`ModuleErrorId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `Macrocycle`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Macrocycle` (
  `MacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteName` longtext NOT NULL,
  `Name` longtext NOT NULL,
  `StartDate` datetime(6) NOT NULL,
  `EndDate` datetime(6) NOT NULL,
  `Notes` longtext DEFAULT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`MacrocycleId`),
  KEY `IX_Macrocycle_AthleteId` (`AthleteId`),
  KEY `IX_Macrocycle_CoachId` (`CoachId`),
  KEY `IX_Macrocycle_TeamId` (`TeamId`),
  CONSTRAINT `FK_Macrocycle_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
  CONSTRAINT `FK_Macrocycle_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE,
  CONSTRAINT `FK_Macrocycle_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `MacrocycleEvent`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `MacrocycleEvent` (
  `MacrocycleEventId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` longtext NOT NULL,
  `Type` longtext NOT NULL,
  `Level` varchar(50) DEFAULT NULL,
  `StartDate` datetime(6) NOT NULL,
  `EndDate` datetime(6) NOT NULL,
  `Location` longtext DEFAULT NULL,
  `Notes` longtext DEFAULT NULL,
  PRIMARY KEY (`MacrocycleEventId`),
  KEY `IX_MacrocycleEvent_MacrocycleId` (`MacrocycleId`),
  CONSTRAINT `FK_MacrocycleEvent_Macrocycle_MacrocycleId` FOREIGN KEY (`MacrocycleId`) REFERENCES `Macrocycle` (`MacrocycleId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `MacrocyclePeriod`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `MacrocyclePeriod` (
  `MacrocyclePeriodId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` longtext NOT NULL,
  `Type` longtext NOT NULL,
  `StageCode` varchar(10) DEFAULT NULL,
  `StartDate` datetime(6) NOT NULL,
  `EndDate` datetime(6) NOT NULL,
  `Weeks` int(11) NOT NULL,
  PRIMARY KEY (`MacrocyclePeriodId`),
  KEY `IX_MacrocyclePeriod_MacrocycleId` (`MacrocycleId`),
  CONSTRAINT `FK_MacrocyclePeriod_Macrocycle_MacrocycleId` FOREIGN KEY (`MacrocycleId`) REFERENCES `Macrocycle` (`MacrocycleId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `Mesocycle`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Mesocycle` (
  `MesocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Number` int(11) NOT NULL,
  `Name` longtext NOT NULL,
  `Type` longtext NOT NULL,
  `StartDate` datetime(6) NOT NULL,
  `EndDate` datetime(6) NOT NULL,
  `Weeks` int(11) NOT NULL,
  `Objective` longtext DEFAULT NULL,
  PRIMARY KEY (`MesocycleId`),
  KEY `IX_Mesocycle_MacrocycleId` (`MacrocycleId`),
  CONSTRAINT `FK_Mesocycle_Macrocycle_MacrocycleId` FOREIGN KEY (`MacrocycleId`) REFERENCES `Macrocycle` (`MacrocycleId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `Microcycle`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Microcycle` (
  `MicrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MicrocycleTypeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `Number` int(11) NOT NULL,
  `WeekNumber` int(11) NOT NULL,
  `StartDate` datetime(6) NOT NULL,
  `EndDate` datetime(6) NOT NULL,
  `Type` longtext NOT NULL,
  `PeriodName` longtext DEFAULT NULL,
  `MesocycleName` longtext DEFAULT NULL,
  `HasPeakPerformance` tinyint(1) NOT NULL,
  `LoadPercentage` double NOT NULL,
  `TrainingDistribution` text DEFAULT NULL,
  PRIMARY KEY (`MicrocycleId`),
  KEY `IX_Microcycle_MacrocycleId` (`MacrocycleId`),
  KEY `IX_Microcycle_MicrocycleTypeId` (`MicrocycleTypeId`),
  CONSTRAINT `FK_Microcycle_Macrocycle_MacrocycleId` FOREIGN KEY (`MacrocycleId`) REFERENCES `Macrocycle` (`MacrocycleId`) ON DELETE CASCADE,
  CONSTRAINT `FK_Microcycle_MicrocycleType_MicrocycleTypeId` FOREIGN KEY (`MicrocycleTypeId`) REFERENCES `MicrocycleType` (`MicrocycleTypeId`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `MicrocycleDay`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `MicrocycleDay` (
  `MicrocycleDayId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MicrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `DayOfWeek` varchar(20) NOT NULL,
  `ThrowPercentage` double NOT NULL,
  `IsCustom` tinyint(1) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`MicrocycleDayId`),
  KEY `IX_MicrocycleDay_MicrocycleId` (`MicrocycleId`),
  CONSTRAINT `FK_MicrocycleDay_Microcycle_MicrocycleId` FOREIGN KEY (`MicrocycleId`) REFERENCES `Microcycle` (`MicrocycleId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `MicrocycleType`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `MicrocycleType` (
  `MicrocycleTypeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` varchar(100) NOT NULL,
  `ShortCode` varchar(10) DEFAULT NULL,
  `Description` varchar(500) DEFAULT NULL,
  `Status` tinyint(1) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`MicrocycleTypeId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `MicrocycleTypeDayDefault`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `MicrocycleTypeDayDefault` (
  `MicrocycleTypeDayDefaultId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MicrocycleTypeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `DayOfWeek` varchar(20) NOT NULL,
  `ThrowPercentage` double NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`MicrocycleTypeDayDefaultId`),
  KEY `IX_MicrocycleTypeDayDefault_CoachId` (`CoachId`),
  KEY `IX_MicrocycleTypeDayDefault_MicrocycleTypeId` (`MicrocycleTypeId`),
  CONSTRAINT `FK_MicrocycleTypeDayDefault_MicrocycleType_MicrocycleTypeId` FOREIGN KEY (`MicrocycleTypeId`) REFERENCES `MicrocycleType` (`MicrocycleTypeId`) ON DELETE CASCADE,
  CONSTRAINT `FK_MicrocycleTypeDayDefault_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `ModuleError`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `ModuleError` (
  `ModuleErrorId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` longtext NOT NULL,
  `Description` longtext NOT NULL,
  PRIMARY KEY (`ModuleErrorId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

INSERT INTO `ModuleError` (`ModuleErrorId`, `Name`, `Description`) VALUES ('00000000-0000-0000-0000-0000000000a1','General','Módulo general');
DROP TABLE IF EXISTS `NotificationMessage`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `NotificationMessage` (
  `NotificationMessageId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Message` longtext DEFAULT NULL,
  `Status` tinyint(1) DEFAULT NULL,
  `Image` longtext DEFAULT NULL,
  `SenderId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ReceiverId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `NotificationTypeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ReferenceId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  PRIMARY KEY (`NotificationMessageId`),
  KEY `IX_NotificationMessage_NotificationTypeId` (`NotificationTypeId`),
  KEY `IX_NotificationMessage_ReceiverId` (`ReceiverId`),
  KEY `IX_NotificationMessage_SenderId` (`SenderId`),
  CONSTRAINT `FK_NotificationMessage_NotificationType_NotificationTypeId` FOREIGN KEY (`NotificationTypeId`) REFERENCES `NotificationType` (`NotificationTypeId`) ON DELETE CASCADE,
  CONSTRAINT `FK_NotificationMessage_User_ReceiverId` FOREIGN KEY (`ReceiverId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE,
  CONSTRAINT `FK_NotificationMessage_User_SenderId` FOREIGN KEY (`SenderId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `NotificationType`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `NotificationType` (
  `NotificationTypeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` longtext DEFAULT NULL,
  `Description` longtext DEFAULT NULL,
  `Status` tinyint(1) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`NotificationTypeId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

INSERT INTO `NotificationType` (`NotificationTypeId`, `Name`, `Description`, `Status`, `CreatedAt`, `UpdatedAt`) VALUES ('00000000-0000-0000-0000-0000000000b1','General','Notificación general',1,'2024-01-01 00:00:00.000000',NULL);
INSERT INTO `NotificationType` (`NotificationTypeId`, `Name`, `Description`, `Status`, `CreatedAt`, `UpdatedAt`) VALUES ('00000000-0000-0000-0000-0000000000b2','Invitación a equipo','Invitación para unirse a un equipo',1,'2024-01-01 00:00:00.000000',NULL);
DROP TABLE IF EXISTS `Payment`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Payment` (
  `PaymentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `SubscriptionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `StripePaymentIntentId` longtext DEFAULT NULL,
  `StripeInvoiceId` longtext DEFAULT NULL,
  `AmountInCents` int(11) NOT NULL,
  `Currency` varchar(3) NOT NULL,
  `Status` varchar(20) NOT NULL,
  `PaymentMethod` varchar(20) DEFAULT NULL,
  `Description` varchar(500) DEFAULT NULL,
  `PaymentDate` datetime(6) NOT NULL,
  `ProcessedAt` datetime(6) DEFAULT NULL,
  `RefundedAt` datetime(6) DEFAULT NULL,
  `RefundedAmountInCents` int(11) DEFAULT NULL,
  `FailureReason` longtext DEFAULT NULL,
  `FailureCode` longtext DEFAULT NULL,
  `Metadata` longtext DEFAULT NULL,
  `ReceiptNumber` longtext DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`PaymentId`),
  KEY `IX_Payment_SubscriptionId` (`SubscriptionId`),
  KEY `IX_Payment_UserId` (`UserId`),
  CONSTRAINT `FK_Payment_Subscription_SubscriptionId` FOREIGN KEY (`SubscriptionId`) REFERENCES `Subscription` (`SubscriptionId`) ON DELETE CASCADE,
  CONSTRAINT `FK_Payment_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `Pqrs`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Pqrs` (
  `PqrsId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FilingNumber` varchar(20) NOT NULL,
  `Type` varchar(20) NOT NULL,
  `Status` varchar(20) NOT NULL,
  `Subject` varchar(200) NOT NULL,
  `Description` varchar(4000) NOT NULL,
  `RequesterId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AssignedToId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `DueDate` datetime(6) NOT NULL,
  `Response` varchar(4000) DEFAULT NULL,
  `RespondedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `RespondedAt` datetime(6) DEFAULT NULL,
  `ClosedAt` datetime(6) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`PqrsId`),
  UNIQUE KEY `IX_Pqrs_FilingNumber` (`FilingNumber`),
  KEY `IX_Pqrs_AssignedToId` (`AssignedToId`),
  KEY `IX_Pqrs_RequesterId` (`RequesterId`),
  KEY `IX_Pqrs_Status_DueDate` (`Status`,`DueDate`),
  CONSTRAINT `FK_Pqrs_User_AssignedToId` FOREIGN KEY (`AssignedToId`) REFERENCES `User` (`UserId`) ON DELETE SET NULL,
  CONSTRAINT `FK_Pqrs_User_RequesterId` FOREIGN KEY (`RequesterId`) REFERENCES `User` (`UserId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `PqrsEvent`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `PqrsEvent` (
  `PqrsEventId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `PqrsId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Type` varchar(20) NOT NULL,
  `FromStatus` varchar(20) DEFAULT NULL,
  `ToStatus` varchar(20) DEFAULT NULL,
  `Message` varchar(4000) DEFAULT NULL,
  `IsInternal` tinyint(1) NOT NULL,
  `AuthorId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`PqrsEventId`),
  KEY `IX_PqrsEvent_AuthorId` (`AuthorId`),
  KEY `IX_PqrsEvent_PqrsId_CreatedAt` (`PqrsId`,`CreatedAt`),
  CONSTRAINT `FK_PqrsEvent_Pqrs_PqrsId` FOREIGN KEY (`PqrsId`) REFERENCES `Pqrs` (`PqrsId`) ON DELETE CASCADE,
  CONSTRAINT `FK_PqrsEvent_User_AuthorId` FOREIGN KEY (`AuthorId`) REFERENCES `User` (`UserId`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `RefreshToken`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `RefreshToken` (
  `RefreshTokenId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TokenHash` varchar(64) NOT NULL,
  `FamilyId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `ExpiresAt` datetime(6) NOT NULL,
  `RevokedAt` datetime(6) DEFAULT NULL,
  `RevokedReason` varchar(32) DEFAULT NULL,
  `ReplacedByTokenId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CreatedByIp` varchar(45) DEFAULT NULL,
  PRIMARY KEY (`RefreshTokenId`),
  UNIQUE KEY `IX_RefreshToken_TokenHash` (`TokenHash`),
  KEY `IX_RefreshToken_FamilyId` (`FamilyId`),
  KEY `IX_RefreshToken_UserId` (`UserId`),
  CONSTRAINT `FK_RefreshToken_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `Rol`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Rol` (
  `RolId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Description` longtext NOT NULL,
  PRIMARY KEY (`RolId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

INSERT INTO `Rol` (`RolId`, `Description`) VALUES ('00000000-0000-0000-0000-000000000001','Admin');
INSERT INTO `Rol` (`RolId`, `Description`) VALUES ('00000000-0000-0000-0000-000000000002','Coach');
INSERT INTO `Rol` (`RolId`, `Description`) VALUES ('00000000-0000-0000-0000-000000000003','Atleta');
INSERT INTO `Rol` (`RolId`, `Description`) VALUES ('00000000-0000-0000-0000-000000000004','Soporte');
DROP TABLE IF EXISTS `SaremasAthleteEvaluation`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `SaremasAthleteEvaluation` (
  `SaremasAthleteEvaluationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `SaremasEvalId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteName` longtext DEFAULT NULL,
  PRIMARY KEY (`SaremasAthleteEvaluationId`),
  KEY `IX_SaremasAthleteEvaluation_AthleteId` (`AthleteId`),
  KEY `IX_SaremasAthleteEvaluation_SaremasEvalId` (`SaremasEvalId`),
  CONSTRAINT `FK_SaremasAthleteEvaluation_SaremasEvaluation_SaremasEvalId` FOREIGN KEY (`SaremasEvalId`) REFERENCES `SaremasEvaluation` (`SaremasEvaluationId`) ON DELETE CASCADE,
  CONSTRAINT `FK_SaremasAthleteEvaluation_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `SaremasEvaluation`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `SaremasEvaluation` (
  `SaremasEvaluationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Description` longtext DEFAULT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `EvaluationDate` datetime(6) NOT NULL,
  `State` longtext DEFAULT NULL,
  `TotalScore` int(11) DEFAULT NULL,
  `AverageScore` double DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`SaremasEvaluationId`),
  KEY `IX_SaremasEvaluation_CoachId` (`CoachId`),
  KEY `IX_SaremasEvaluation_TeamId` (`TeamId`),
  CONSTRAINT `FK_SaremasEvaluation_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
  CONSTRAINT `FK_SaremasEvaluation_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `SaremasThrow`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `SaremasThrow` (
  `SaremasThrowId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `SaremasEvalId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ThrowNumber` int(11) NOT NULL,
  `Diagonal` longtext NOT NULL,
  `TechnicalComponent` longtext NOT NULL,
  `ScoreObtained` int(11) NOT NULL,
  `Observations` longtext DEFAULT NULL,
  `FailureTags` longtext DEFAULT NULL,
  `Status` tinyint(1) NOT NULL,
  `WhiteBallX` double DEFAULT NULL,
  `WhiteBallY` double DEFAULT NULL,
  `ColorBallX` double DEFAULT NULL,
  `ColorBallY` double DEFAULT NULL,
  `EstimatedDistance` double DEFAULT NULL,
  `LaunchPointX` double DEFAULT NULL,
  `LaunchPointY` double DEFAULT NULL,
  `DistanceToLaunchPoint` double DEFAULT NULL,
  `Timestamp` datetime(6) NOT NULL,
  PRIMARY KEY (`SaremasThrowId`),
  KEY `IX_SaremasThrow_AthleteId` (`AthleteId`),
  KEY `IX_SaremasThrow_SaremasEvalId` (`SaremasEvalId`),
  CONSTRAINT `FK_SaremasThrow_SaremasEvaluation_SaremasEvalId` FOREIGN KEY (`SaremasEvalId`) REFERENCES `SaremasEvaluation` (`SaremasEvaluationId`) ON DELETE CASCADE,
  CONSTRAINT `FK_SaremasThrow_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `Session`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Session` (
  `SessionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  PRIMARY KEY (`SessionId`),
  UNIQUE KEY `IX_Session_UserId` (`UserId`),
  CONSTRAINT `FK_Session_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `SessionPart`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `SessionPart` (
  `SessionPartId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TrainingSessionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` longtext NOT NULL,
  `Order` int(11) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`SessionPartId`),
  KEY `IX_SessionPart_TrainingSessionId` (`TrainingSessionId`),
  CONSTRAINT `FK_SessionPart_TrainingSession_TrainingSessionId` FOREIGN KEY (`TrainingSessionId`) REFERENCES `TrainingSession` (`TrainingSessionId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `SessionSection`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `SessionSection` (
  `SessionSectionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `SessionPartId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` longtext NOT NULL,
  `NumberOfThrows` int(11) NOT NULL,
  `Status` longtext NOT NULL,
  `IsOwnDiagonal` tinyint(1) NOT NULL,
  `StartTime` datetime(6) DEFAULT NULL,
  `EndTime` datetime(6) DEFAULT NULL,
  `Observation` text DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`SessionSectionId`),
  KEY `IX_SessionSection_SessionPartId` (`SessionPartId`),
  CONSTRAINT `FK_SessionSection_SessionPart_SessionPartId` FOREIGN KEY (`SessionPartId`) REFERENCES `SessionPart` (`SessionPartId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `StrengthStatistics`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `StrengthStatistics` (
  `StrengthStatisticsId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `EffectivenessPercentage` double NOT NULL,
  `AccuracyPercentage` double NOT NULL,
  `EffectiveThrow` int(11) NOT NULL,
  `FailedThrow` int(11) NOT NULL,
  `ShortThrow` int(11) NOT NULL,
  `MediumThrow` int(11) NOT NULL,
  `LongThrow` double NOT NULL,
  `ShortEffectivenessPercentage` double NOT NULL,
  `MediumEffectivenessPercentage` double NOT NULL,
  `LongEffectivenessPercentage` double NOT NULL,
  `ShortThrowAccuracy` int(11) NOT NULL,
  `MediumThrowAccuracy` int(11) NOT NULL,
  `LongThrowAccuracy` int(11) NOT NULL,
  `ShortAccuracyPercentage` double NOT NULL,
  `MediumAccuracyPercentage` double NOT NULL,
  `LongAccuracyPercentage` double NOT NULL,
  `AssessStrengthId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  PRIMARY KEY (`StrengthStatisticsId`),
  KEY `IX_StrengthStatistics_AssessStrengthId` (`AssessStrengthId`),
  KEY `IX_StrengthStatistics_AthleteId` (`AthleteId`),
  CONSTRAINT `FK_StrengthStatistics_AssessStrength_AssessStrengthId` FOREIGN KEY (`AssessStrengthId`) REFERENCES `AssessStrength` (`AssessStrengthId`) ON DELETE CASCADE,
  CONSTRAINT `FK_StrengthStatistics_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `Subscription`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Subscription` (
  `SubscriptionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `SubscriptionTypeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `StripeSubscriptionId` longtext DEFAULT NULL,
  `StripeCustomerId` longtext DEFAULT NULL,
  `Status` varchar(20) NOT NULL,
  `StartDate` datetime(6) NOT NULL,
  `EndDate` datetime(6) DEFAULT NULL,
  `NextRenewalDate` datetime(6) DEFAULT NULL,
  `CanceledAt` datetime(6) DEFAULT NULL,
  `IsTrial` tinyint(1) NOT NULL,
  `TrialEndDate` datetime(6) DEFAULT NULL,
  `IsAnnual` tinyint(1) NOT NULL,
  `PricePaidInCents` int(11) DEFAULT NULL,
  `Currency` varchar(3) NOT NULL,
  `Notes` longtext DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`SubscriptionId`),
  KEY `IX_Subscription_SubscriptionTypeId` (`SubscriptionTypeId`),
  KEY `IX_Subscription_UserId` (`UserId`),
  CONSTRAINT `FK_Subscription_SubscriptionType_SubscriptionTypeId` FOREIGN KEY (`SubscriptionTypeId`) REFERENCES `SubscriptionType` (`SubscriptionTypeId`) ON DELETE CASCADE,
  CONSTRAINT `FK_Subscription_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `SubscriptionType`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `SubscriptionType` (
  `SubscriptionTypeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` varchar(50) NOT NULL,
  `Description` varchar(500) DEFAULT NULL,
  `PriceInCents` int(11) NOT NULL,
  `AnnualPriceInCents` int(11) DEFAULT NULL,
  `StripeProductId` longtext DEFAULT NULL,
  `StripeMonthlyPriceId` longtext DEFAULT NULL,
  `StripeAnnualPriceId` longtext DEFAULT NULL,
  `Features` longtext DEFAULT NULL,
  `TeamLimit` int(11) DEFAULT NULL,
  `AthleteLimit` int(11) DEFAULT NULL,
  `MonthlyEvaluationLimit` int(11) DEFAULT NULL,
  `HasAdvancedStatistics` tinyint(1) NOT NULL,
  `HasPremiumChat` tinyint(1) NOT NULL,
  `IsActive` tinyint(1) NOT NULL,
  `IsDefault` tinyint(1) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`SubscriptionTypeId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `SupportTicket`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `SupportTicket` (
  `TicketId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TicketNumber` varchar(20) NOT NULL,
  `Subject` varchar(200) NOT NULL,
  `Description` varchar(4000) NOT NULL,
  `Category` varchar(20) NOT NULL,
  `Priority` varchar(20) NOT NULL,
  `Status` varchar(20) NOT NULL,
  `RequesterId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AssignedToId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `DueAt` datetime(6) NOT NULL,
  `FirstResponseAt` datetime(6) DEFAULT NULL,
  `ResolvedAt` datetime(6) DEFAULT NULL,
  `ClosedAt` datetime(6) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`TicketId`),
  UNIQUE KEY `IX_SupportTicket_TicketNumber` (`TicketNumber`),
  KEY `IX_SupportTicket_AssignedToId` (`AssignedToId`),
  KEY `IX_SupportTicket_RequesterId` (`RequesterId`),
  KEY `IX_SupportTicket_Status_Priority` (`Status`,`Priority`),
  CONSTRAINT `FK_SupportTicket_User_AssignedToId` FOREIGN KEY (`AssignedToId`) REFERENCES `User` (`UserId`) ON DELETE SET NULL,
  CONSTRAINT `FK_SupportTicket_User_RequesterId` FOREIGN KEY (`RequesterId`) REFERENCES `User` (`UserId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `Team`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Team` (
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `NameTeam` longtext DEFAULT NULL,
  `Description` longtext DEFAULT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Status` tinyint(1) DEFAULT NULL,
  `Image` longtext DEFAULT NULL,
  `Bc1` tinyint(1) DEFAULT NULL,
  `Bc2` tinyint(1) DEFAULT NULL,
  `Bc3` tinyint(1) DEFAULT NULL,
  `Bc4` tinyint(1) DEFAULT NULL,
  `Pairs` tinyint(1) DEFAULT NULL,
  `Teams` tinyint(1) DEFAULT NULL,
  `Country` longtext DEFAULT NULL,
  `Region` longtext DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`TeamId`),
  KEY `IX_Team_CoachId` (`CoachId`),
  CONSTRAINT `FK_Team_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `TeamUser`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `TeamUser` (
  `IdTeamUser` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `DateCreation` datetime(6) NOT NULL,
  `Status` tinyint(1) NOT NULL,
  PRIMARY KEY (`IdTeamUser`),
  KEY `IX_TeamUser_TeamId` (`TeamId`),
  KEY `IX_TeamUser_UserId` (`UserId`),
  CONSTRAINT `FK_TeamUser_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
  CONSTRAINT `FK_TeamUser_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `TicketMessage`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `TicketMessage` (
  `TicketMessageId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TicketId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AuthorId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `Body` varchar(4000) NOT NULL,
  `IsInternal` tinyint(1) NOT NULL,
  `IsSystem` tinyint(1) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`TicketMessageId`),
  KEY `IX_TicketMessage_AuthorId` (`AuthorId`),
  KEY `IX_TicketMessage_TicketId_CreatedAt` (`TicketId`,`CreatedAt`),
  CONSTRAINT `FK_TicketMessage_SupportTicket_TicketId` FOREIGN KEY (`TicketId`) REFERENCES `SupportTicket` (`TicketId`) ON DELETE CASCADE,
  CONSTRAINT `FK_TicketMessage_User_AuthorId` FOREIGN KEY (`AuthorId`) REFERENCES `User` (`UserId`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `TrainingSession`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `TrainingSession` (
  `TrainingSessionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MicrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `DayOfWeek` longtext NOT NULL,
  `Duration` int(11) NOT NULL,
  `Status` longtext NOT NULL,
  `StartTime` datetime(6) DEFAULT NULL,
  `EndTime` datetime(6) DEFAULT NULL,
  `PhotoEvidence1` longtext DEFAULT NULL,
  `PhotoEvidence2` longtext DEFAULT NULL,
  `PhotoEvidence3` longtext DEFAULT NULL,
  `PhotoEvidence4` longtext DEFAULT NULL,
  `ThrowPercentage` double NOT NULL,
  `TotalThrowsBase` int(11) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`TrainingSessionId`),
  KEY `IX_TrainingSession_MicrocycleId` (`MicrocycleId`),
  CONSTRAINT `FK_TrainingSession_Microcycle_MicrocycleId` FOREIGN KEY (`MicrocycleId`) REFERENCES `Microcycle` (`MicrocycleId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `User`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `User` (
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Dni` longtext DEFAULT NULL,
  `FirstName` longtext DEFAULT NULL,
  `LastName` longtext DEFAULT NULL,
  `Email` longtext DEFAULT NULL,
  `Password` longtext DEFAULT NULL,
  `Address` longtext DEFAULT NULL,
  `Country` longtext DEFAULT NULL,
  `Image` longtext DEFAULT NULL,
  `Category` longtext DEFAULT NULL,
  `Seniority` datetime(6) DEFAULT NULL,
  `Status` tinyint(1) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  `DisabledAt` datetime(6) DEFAULT NULL,
  `DisabledReason` varchar(250) DEFAULT NULL,
  `LastLoginAt` datetime(6) DEFAULT NULL,
  `MustChangePassword` tinyint(1) NOT NULL DEFAULT 0,
  `DeletedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`UserId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `UserRol`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `UserRol` (
  `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `RolId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `DateCreation` datetime(6) NOT NULL,
  PRIMARY KEY (`Id`),
  KEY `IX_UserRol_RolId` (`RolId`),
  KEY `IX_UserRol_UserId` (`UserId`),
  CONSTRAINT `FK_UserRol_Rol_RolId` FOREIGN KEY (`RolId`) REFERENCES `Rol` (`RolId`) ON DELETE CASCADE,
  CONSTRAINT `FK_UserRol_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `__EFMigrationsHistory`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `__EFMigrationsHistory` (
  `MigrationId` varchar(150) NOT NULL,
  `ProductVersion` varchar(32) NOT NULL,
  PRIMARY KEY (`MigrationId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`) VALUES ('20260804044159_InitialGuidMigration','9.0.8');
INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`) VALUES ('20261117053814_AddRefreshTokens','9.0.8');
INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`) VALUES ('20261118203405_McLeanWellnessQuestionnaire','9.0.8');
INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`) VALUES ('20261130170256_BackOfficeSupport','9.0.8');
INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`) VALUES ('20261209190000_AddUserDeletedAt','9.0.8');
/*!40103 SET TIME_ZONE=@OLD_TIME_ZONE */;

/*!40101 SET SQL_MODE=@OLD_SQL_MODE */;
/*!40014 SET FOREIGN_KEY_CHECKS=@OLD_FOREIGN_KEY_CHECKS */;
/*!40014 SET UNIQUE_CHECKS=@OLD_UNIQUE_CHECKS */;
/*!40111 SET SQL_NOTES=@OLD_SQL_NOTES */;

