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

DROP TABLE IF EXISTS `AdminAuditLog`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `AdminAuditLog` (
  `AdminAuditLogId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ActorId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Method` varchar(8) NOT NULL,
  `Path` varchar(300) NOT NULL,
  `Query` varchar(300) DEFAULT NULL,
  `StatusCode` int(11) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`AdminAuditLogId`),
  KEY `IX_AdminAuditLog_Created` (`CreatedAt`),
  KEY `IX_AdminAuditLog_Actor` (`ActorId`,`CreatedAt`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `Announcement`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Announcement` (
  `AnnouncementId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Title` varchar(150) NOT NULL,
  `Message` text NOT NULL,
  `Audience` varchar(40) NOT NULL,
  `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `SendEmail` tinyint(1) NOT NULL DEFAULT 0,
  `SentById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Recipients` int(11) NOT NULL DEFAULT 0,
  `EmailsSent` int(11) NOT NULL DEFAULT 0,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`AnnouncementId`),
  KEY `IX_Announcement_Created` (`CreatedAt`)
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
  `HandMode` varchar(10) DEFAULT NULL,
  `Hand` varchar(10) DEFAULT NULL,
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
  `HandMode` varchar(10) DEFAULT NULL,
  `Hand` varchar(10) DEFAULT NULL,
  `Source` varchar(20) DEFAULT NULL,
  PRIMARY KEY (`AssessStrengthId`),
  KEY `IX_AssessStrength_CoachId` (`CoachId`),
  KEY `IX_AssessStrength_TeamId` (`TeamId`),
  CONSTRAINT `FK_AssessStrength_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
  CONSTRAINT `FK_AssessStrength_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `AthleteAchievement`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `AthleteAchievement` (
  `AthleteAchievementId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Tournament` varchar(200) NOT NULL,
  `EventDate` datetime(6) NOT NULL,
  `Level` varchar(20) NOT NULL,
  `Location` varchar(150) DEFAULT NULL,
  `Category` varchar(20) DEFAULT NULL,
  `Modality` varchar(20) DEFAULT NULL,
  `Medal` varchar(20) NOT NULL,
  `Position` int(11) DEFAULT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CoachName` varchar(150) DEFAULT NULL,
  `Notes` varchar(1000) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `TeamName` varchar(150) DEFAULT NULL,
  `PlaceCode` varchar(10) DEFAULT NULL,
  PRIMARY KEY (`AthleteAchievementId`),
  KEY `IX_AthleteAchievement_Athlete_Date` (`AthleteId`,`EventDate`),
  KEY `IX_AthleteAchievement_Coach` (`CoachId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `AthleteAchievementCoach`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `AthleteAchievementCoach` (
  `AthleteAchievementCoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteAchievementId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CoachName` varchar(150) DEFAULT NULL,
  `TeamName` varchar(150) DEFAULT NULL,
  `ShowOnProfile` tinyint(1) NOT NULL DEFAULT 1,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`AthleteAchievementCoachId`),
  KEY `IX_AthleteAchievementCoach_Achievement` (`AthleteAchievementId`),
  KEY `IX_AthleteAchievementCoach_Coach` (`CoachId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `AthleteAvailability`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `AthleteAvailability` (
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `DaysJson` text NOT NULL,
  `Notes` varchar(300) DEFAULT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`AthleteId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `AthleteThrowTimeTest`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `AthleteThrowTimeTest` (
  `AthleteThrowTimeTestId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `TestDate` datetime(6) NOT NULL,
  `ThrowsJson` text NOT NULL,
  `SetupAverage` double NOT NULL,
  `GestureAverage` double NOT NULL,
  `CollectAverage` double NOT NULL,
  `SecondsPerBall` double NOT NULL,
  `Notes` varchar(500) DEFAULT NULL,
  PRIMARY KEY (`AthleteThrowTimeTestId`),
  KEY `IX_AthleteThrowTimeTest_Athlete` (`AthleteId`,`TestDate`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `AthleteVpm`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `AthleteVpm` (
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `BaseVpm` int(11) NOT NULL,
  `UpdatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  `SecondsPerBall` double DEFAULT NULL,
  `SessionMinutes` int(11) DEFAULT NULL,
  `PhysicalMinutes` int(11) DEFAULT NULL,
  `TheoryMinutes` int(11) DEFAULT NULL,
  `PsychologyMinutes` int(11) DEFAULT NULL,
  `VpmSource` varchar(10) DEFAULT NULL,
  PRIMARY KEY (`AthleteId`)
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

DROP TABLE IF EXISTS `BankBlock`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `BankBlock` (
  `BankBlockId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `OwnerId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Key` varchar(20) NOT NULL,
  `Name` varchar(40) NOT NULL,
  `Order` int(11) NOT NULL DEFAULT 0,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`BankBlockId`),
  UNIQUE KEY `UX_BankBlock_Key` (`Key`),
  KEY `IX_BankBlock_Owner` (`OwnerId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `BankExercise`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `BankExercise` (
  `BankExerciseId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `OwnerId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `ComponentKey` varchar(20) NOT NULL,
  `Code` varchar(10) NOT NULL,
  `Name` varchar(80) NOT NULL,
  `Objective` varchar(500) DEFAULT NULL,
  `Description` varchar(2000) DEFAULT NULL,
  `Method` varchar(30) NOT NULL,
  `Modalities` varchar(60) DEFAULT NULL,
  `Categories` varchar(30) DEFAULT NULL,
  `Level` varchar(15) NOT NULL,
  `DefaultThrows` int(11) DEFAULT NULL,
  `ThrowsPerSet` int(11) DEFAULT NULL,
  `GoalMode` varchar(10) DEFAULT NULL,
  `MinHitsPerSet` int(11) DEFAULT NULL,
  `TargetHits` int(11) DEFAULT NULL,
  `Modality` varchar(15) DEFAULT NULL,
  `Box` int(11) DEFAULT NULL,
  `Distance` varchar(10) DEFAULT NULL,
  `Meters` double DEFAULT NULL,
  `JackX` int(11) DEFAULT NULL,
  `JackY` int(11) DEFAULT NULL,
  `Visibility` varchar(10) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  `DeletedAt` datetime(6) DEFAULT NULL,
  `PlayJson` text DEFAULT NULL,
  `BaseKey` varchar(40) DEFAULT NULL,
  PRIMARY KEY (`BankExerciseId`),
  KEY `IX_BankExercise_Owner` (`OwnerId`),
  KEY `IX_BankExercise_Visibility` (`Visibility`,`DeletedAt`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `BiomedConsent`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `BiomedConsent` (
  `BiomedConsentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ProfessionalId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Status` varchar(10) NOT NULL,
  `DecidedAt` datetime(6) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`BiomedConsentId`),
  UNIQUE KEY `UX_BiomedConsent` (`OrganizationId`,`AthleteId`,`ProfessionalId`),
  KEY `IX_BiomedConsent_Professional` (`ProfessionalId`,`Status`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `BocciaBall`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `BocciaBall` (
  `BocciaBallId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Color` varchar(10) NOT NULL,
  `Name` varchar(60) NOT NULL,
  `Notes` varchar(200) DEFAULT NULL,
  `Selected` tinyint(1) NOT NULL DEFAULT 0,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  `Brand` varchar(60) DEFAULT NULL,
  `Model` varchar(60) DEFAULT NULL,
  `Hardness` varchar(12) DEFAULT NULL,
  `WeightG` double DEFAULT NULL,
  `Cover` varchar(12) DEFAULT NULL,
  PRIMARY KEY (`BocciaBallId`),
  KEY `IX_BocciaBall_Athlete` (`AthleteId`,`Color`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `BocciaBallCalibration`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `BocciaBallCalibration` (
  `BocciaBallCalibrationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `BocciaBallId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `RampHeightCm` double NOT NULL,
  `DistanceCm` double NOT NULL,
  `MeasuredAt` datetime(6) NOT NULL,
  `Floor` varchar(12) NOT NULL DEFAULT 'baldosa',
  `IsOut` tinyint(1) NOT NULL DEFAULT 0,
  PRIMARY KEY (`BocciaBallCalibrationId`),
  KEY `IX_BocciaBallCalibration_Ball` (`BocciaBallId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `BocciaBallChange`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `BocciaBallChange` (
  `BocciaBallChangeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `BocciaBallId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Kind` varchar(10) NOT NULL,
  `BallName` varchar(60) NOT NULL,
  `Color` varchar(10) NOT NULL,
  `Detail` varchar(140) DEFAULT NULL,
  `ChangedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`BocciaBallChangeId`),
  KEY `IX_BocciaBallChange_Athlete` (`AthleteId`,`ChangedAt`)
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

DROP TABLE IF EXISTS `ClinicalBackground`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `ClinicalBackground` (
  `ClinicalBackgroundId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Conditions` text DEFAULT NULL,
  `Surgeries` text DEFAULT NULL,
  `Allergies` text DEFAULT NULL,
  `Medications` text DEFAULT NULL,
  `Notes` text DEFAULT NULL,
  `UpdatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`ClinicalBackgroundId`),
  UNIQUE KEY `UX_ClinicalBackground` (`OrganizationId`,`AthleteId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `ClinicalNote`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `ClinicalNote` (
  `ClinicalNoteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AuthorId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Specialty` varchar(12) NOT NULL,
  `Type` varchar(10) NOT NULL,
  `HealthProblemId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `Subjective` text DEFAULT NULL,
  `Objective` text DEFAULT NULL,
  `Plan` text DEFAULT NULL,
  `NextControl` datetime(6) DEFAULT NULL,
  `Visibility` varchar(10) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`ClinicalNoteId`),
  KEY `IX_ClinicalNote_Athlete` (`OrganizationId`,`AthleteId`,`CreatedAt`),
  KEY `IX_ClinicalNote_Problem` (`HealthProblemId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `CoachActivity`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `CoachActivity` (
  `CoachActivityId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `Title` varchar(150) NOT NULL,
  `Type` varchar(30) NOT NULL,
  `StartAt` datetime(6) NOT NULL,
  `EndAt` datetime(6) NOT NULL,
  `AllDay` tinyint(1) NOT NULL DEFAULT 0,
  `Location` varchar(200) DEFAULT NULL,
  `Notes` varchar(2000) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`CoachActivityId`),
  KEY `IX_CoachActivity_Coach_Start` (`CoachId`,`StartAt`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `CoachMesocycleDistribution`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `CoachMesocycleDistribution` (
  `CoachMesocycleDistributionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MesocycleType` varchar(30) NOT NULL,
  `FisicaGeneral` double NOT NULL,
  `FisicaEspecial` double NOT NULL,
  `Tecnica` double NOT NULL,
  `Tactica` double NOT NULL,
  `Teorica` double NOT NULL,
  `Psicologica` double NOT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`CoachMesocycleDistributionId`),
  UNIQUE KEY `IX_CoachMesocycleDistribution_Coach_Type` (`CoachId`,`MesocycleType`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `CoachMicroTemplate`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `CoachMicroTemplate` (
  `CoachMicroTemplateId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TypeKey` varchar(30) NOT NULL,
  `Json` longtext NOT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`CoachMicroTemplateId`),
  UNIQUE KEY `IX_CoachMicroTemplate_Coach_Type` (`CoachId`,`TypeKey`)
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

DROP TABLE IF EXISTS `CommunityProfile`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `CommunityProfile` (
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Headline` varchar(120) DEFAULT NULL,
  `Bio` varchar(1000) DEFAULT NULL,
  `YearsExperience` int(11) DEFAULT NULL,
  `Education` varchar(120) DEFAULT NULL,
  `Languages` varchar(120) DEFAULT NULL,
  `OtherRoles` varchar(120) DEFAULT NULL,
  `Visibility` varchar(12) NOT NULL DEFAULT 'public',
  `UpdatedAt` datetime(6) NOT NULL,
  `AthletesVisibility` varchar(12) NOT NULL DEFAULT 'public',
  PRIMARY KEY (`UserId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `CommunityProfileItem`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `CommunityProfileItem` (
  `CommunityProfileItemId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Kind` varchar(12) NOT NULL,
  `Category` varchar(16) DEFAULT NULL,
  `Title` varchar(150) NOT NULL,
  `Organization` varchar(150) DEFAULT NULL,
  `Place` varchar(120) DEFAULT NULL,
  `StartYear` int(11) DEFAULT NULL,
  `EndYear` int(11) DEFAULT NULL,
  `Description` varchar(500) DEFAULT NULL,
  `Visibility` varchar(12) NOT NULL DEFAULT 'public',
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`CommunityProfileItemId`),
  KEY `IX_CommunityProfileItem_User` (`UserId`,`Kind`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `Competition`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Competition` (
  `CompetitionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` varchar(200) NOT NULL,
  `Level` varchar(20) NOT NULL,
  `Category` varchar(20) DEFAULT NULL,
  `Modality` varchar(20) DEFAULT NULL,
  `Location` varchar(150) DEFAULT NULL,
  `StartDate` datetime(6) NOT NULL,
  `EndDate` datetime(6) DEFAULT NULL,
  `Notes` varchar(1000) DEFAULT NULL,
  `Status` varchar(12) NOT NULL,
  `CreatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  `PlaceCode` varchar(10) DEFAULT NULL,
  `ResultsPending` tinyint(1) NOT NULL DEFAULT 0,
  PRIMARY KEY (`CompetitionId`),
  KEY `IX_Competition_CreatedById` (`CreatedById`),
  KEY `IX_Competition_OrganizationId` (`OrganizationId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `CompetitionAthlete`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `CompetitionAthlete` (
  `CompetitionAthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CompetitionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Medal` varchar(20) DEFAULT NULL,
  `Position` int(11) DEFAULT NULL,
  `AchievementId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`CompetitionAthleteId`),
  UNIQUE KEY `UX_CompetitionAthlete` (`CompetitionId`,`AthleteId`),
  KEY `IX_CompetitionAthlete_AthleteId` (`AthleteId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `CompetitionEntry`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `CompetitionEntry` (
  `CompetitionEntryId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CompetitionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Event` varchar(20) NOT NULL,
  `Branch` varchar(12) NOT NULL,
  `Delegation` varchar(150) NOT NULL,
  `Position` int(11) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`CompetitionEntryId`),
  KEY `IX_CompetitionEntry_Competition` (`CompetitionId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `CompetitionEntryMember`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `CompetitionEntryMember` (
  `CompetitionEntryMemberId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CompetitionEntryId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CompetitionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `LinkedUserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `FirstName` varchar(100) NOT NULL,
  `LastName` varchar(100) NOT NULL,
  `SortOrder` int(11) NOT NULL,
  `AchievementId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  PRIMARY KEY (`CompetitionEntryMemberId`),
  KEY `IX_CompetitionEntryMember_Entry` (`CompetitionEntryId`),
  KEY `IX_CompetitionEntryMember_Competition` (`CompetitionId`),
  KEY `IX_CompetitionEntryMember_User` (`LinkedUserId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `CompetitionGuest`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `CompetitionGuest` (
  `CompetitionGuestId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CompetitionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FirstName` varchar(100) NOT NULL,
  `LastName` varchar(100) NOT NULL,
  `Category` varchar(10) DEFAULT NULL,
  `Email` varchar(256) DEFAULT NULL,
  `CreatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `LinkedUserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `LinkedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`CompetitionGuestId`),
  KEY `IX_CompetitionGuest_Competition` (`CompetitionId`),
  KEY `IX_CompetitionGuest_Email` (`Email`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `CompetitionMatch`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `CompetitionMatch` (
  `CompetitionMatchId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CompetitionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `SourceKind` varchar(8) NOT NULL,
  `SourceId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CandidateUserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `SameCategory` tinyint(1) NOT NULL DEFAULT 0,
  `Status` varchar(10) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `DecidedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `DecidedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`CompetitionMatchId`),
  KEY `IX_CompetitionMatch_Competition` (`CompetitionId`,`Status`),
  KEY `IX_CompetitionMatch_Source` (`SourceId`),
  KEY `IX_CompetitionMatch_Candidate` (`CandidateUserId`)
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
  `FollowUpJson` text DEFAULT NULL,
  PRIMARY KEY (`DailyWellnessId`),
  UNIQUE KEY `IX_DailyWellness_AthleteId_AssessmentDate` (`AthleteId`,`AssessmentDate`),
  KEY `IX_DailyWellness_TeamId` (`TeamId`),
  CONSTRAINT `FK_DailyWellness_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE SET NULL,
  CONSTRAINT `FK_DailyWellness_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `DataShare`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `DataShare` (
  `DataShareId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `RecipientCoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `OwnerCoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `RequestedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Initiator` varchar(12) NOT NULL,
  `Scopes` varchar(80) NOT NULL,
  `Mode` varchar(10) NOT NULL,
  `DurationDays` int(11) DEFAULT NULL,
  `ExpiresAt` datetime(6) DEFAULT NULL,
  `ItemsJson` text DEFAULT NULL,
  `Message` varchar(300) DEFAULT NULL,
  `Status` varchar(12) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `DecidedAt` datetime(6) DEFAULT NULL,
  `RevokedAt` datetime(6) DEFAULT NULL,
  `RevokedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  PRIMARY KEY (`DataShareId`),
  KEY `IX_DataShare_Athlete` (`AthleteId`),
  KEY `IX_DataShare_Recipient` (`RecipientCoachId`,`Status`)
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

DROP TABLE IF EXISTS `DoubleLoadRequest`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `DoubleLoadRequest` (
  `DoubleLoadRequestId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Date` datetime(6) NOT NULL,
  `RequesterId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `RequesterTeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MicrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `NationalTeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Reason` varchar(500) DEFAULT NULL,
  `Status` varchar(12) NOT NULL,
  `DecidedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `DecidedAt` datetime(6) DEFAULT NULL,
  `DecisionNote` varchar(500) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`DoubleLoadRequestId`),
  KEY `IX_DoubleLoadRequest_Athlete_Date` (`AthleteId`,`Date`),
  KEY `IX_DoubleLoadRequest_National` (`NationalTeamId`,`Status`)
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
  `Hand` varchar(10) DEFAULT NULL,
  PRIMARY KEY (`EvaluationDetailDirectionId`),
  KEY `IX_EvaluationDetailDirection_AssessDirectionId` (`AssessDirectionId`),
  KEY `IX_EvaluationDetailDirection_AthleteId` (`AthleteId`),
  KEY `IX_EvalDetailDirection_Assess_Athlete` (`AssessDirectionId`,`AthleteId`),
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
  `Hand` varchar(10) DEFAULT NULL,
  `Deviation` int(11) DEFAULT NULL,
  PRIMARY KEY (`EvaluationDetailStrengthId`),
  KEY `IX_EvaluationDetailStrength_AssessStrengthId` (`AssessStrengthId`),
  KEY `IX_EvaluationDetailStrength_AthleteId` (`AthleteId`),
  KEY `IX_EvalDetailStrength_Assess_Athlete` (`AssessStrengthId`,`AthleteId`),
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

DROP TABLE IF EXISTS `FeatureAvailability`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `FeatureAvailability` (
  `FeatureKey` varchar(80) NOT NULL,
  `Available` tinyint(1) NOT NULL DEFAULT 1,
  `UpdatedAt` datetime(6) NOT NULL,
  `UpdatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  PRIMARY KEY (`FeatureKey`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `FeedComment`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `FeedComment` (
  `FeedCommentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FeedPostId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AuthorId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Text` varchar(2000) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `DeletedAt` datetime(6) DEFAULT NULL,
  `ParentCommentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `ReplyToUserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `HiddenAt` datetime(6) DEFAULT NULL,
  `HiddenReason` varchar(300) DEFAULT NULL,
  `ReportCount` int(11) NOT NULL DEFAULT 0,
  PRIMARY KEY (`FeedCommentId`),
  KEY `IX_FeedComment_Post` (`FeedPostId`,`CreatedAt`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `FeedCommentReaction`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `FeedCommentReaction` (
  `FeedCommentReactionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FeedCommentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Kind` varchar(12) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`FeedCommentReactionId`),
  UNIQUE KEY `UX_FeedCommentReaction_CommentUser` (`FeedCommentId`,`UserId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `FeedCommentReport`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `FeedCommentReport` (
  `FeedCommentReportId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FeedCommentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FeedPostId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ReporterId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Reason` varchar(20) NOT NULL,
  `Details` varchar(500) DEFAULT NULL,
  `Status` varchar(12) NOT NULL,
  `ResolvedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `ResolvedAt` datetime(6) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`FeedCommentReportId`),
  KEY `IX_FeedCommentReport_Status` (`Status`,`CreatedAt`),
  KEY `IX_FeedCommentReport_Comment` (`FeedCommentId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `FeedMention`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `FeedMention` (
  `FeedMentionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FeedPostId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FeedCommentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` varchar(120) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`FeedMentionId`),
  KEY `IX_FeedMention_Post` (`FeedPostId`),
  KEY `IX_FeedMention_User` (`UserId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `FeedModerationLog`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `FeedModerationLog` (
  `FeedModerationLogId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FeedPostId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ModeratorId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Action` varchar(12) NOT NULL,
  `Reason` varchar(24) DEFAULT NULL,
  `Note` varchar(300) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `FeedCommentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  PRIMARY KEY (`FeedModerationLogId`),
  KEY `IX_FeedModerationLog_Created` (`CreatedAt`),
  KEY `IX_FeedModerationLog_Moderator` (`ModeratorId`,`CreatedAt`),
  KEY `IX_FeedModerationLog_Post` (`FeedPostId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `FeedPost`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `FeedPost` (
  `FeedPostId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AuthorId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Text` varchar(4000) NOT NULL,
  `Audience` varchar(12) NOT NULL,
  `CountryCode` varchar(8) DEFAULT NULL,
  `SubdivisionCode` varchar(12) DEFAULT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `ReactionCount` int(11) NOT NULL DEFAULT 0,
  `CommentCount` int(11) NOT NULL DEFAULT 0,
  `ReportCount` int(11) NOT NULL DEFAULT 0,
  `HiddenAt` datetime(6) DEFAULT NULL,
  `HiddenReason` varchar(300) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  `DeletedAt` datetime(6) DEFAULT NULL,
  `ModerationReason` varchar(24) DEFAULT NULL,
  `ReviewedAt` datetime(6) DEFAULT NULL,
  `ReviewedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  PRIMARY KEY (`FeedPostId`),
  KEY `IX_FeedPost_Created` (`CreatedAt`),
  KEY `IX_FeedPost_Author` (`AuthorId`,`CreatedAt`),
  KEY `IX_FeedPost_Audience` (`Audience`,`CountryCode`,`SubdivisionCode`,`CreatedAt`),
  KEY `IX_FeedPost_Team` (`TeamId`,`CreatedAt`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `FeedPostImage`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `FeedPostImage` (
  `FeedPostImageId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FeedPostId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Position` int(11) NOT NULL,
  `ContentType` varchar(40) NOT NULL,
  `SizeBytes` int(11) NOT NULL,
  `Data` longblob NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `StorageKey` varchar(200) DEFAULT NULL,
  PRIMARY KEY (`FeedPostImageId`),
  KEY `IX_FeedPostImage_Post` (`FeedPostId`,`Position`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `FeedPostTag`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `FeedPostTag` (
  `FeedPostTagId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FeedPostId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Tag` varchar(60) NOT NULL,
  `Display` varchar(60) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`FeedPostTagId`),
  KEY `IX_FeedPostTag_Tag` (`Tag`,`CreatedAt`),
  KEY `IX_FeedPostTag_Post` (`FeedPostId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `FeedReaction`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `FeedReaction` (
  `FeedReactionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FeedPostId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Kind` varchar(12) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`FeedReactionId`),
  UNIQUE KEY `UX_FeedReaction_PostUser` (`FeedPostId`,`UserId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `FeedReport`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `FeedReport` (
  `FeedReportId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FeedPostId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ReporterId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Reason` varchar(20) NOT NULL,
  `Details` varchar(500) DEFAULT NULL,
  `Status` varchar(12) NOT NULL,
  `ResolvedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `ResolvedAt` datetime(6) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`FeedReportId`),
  KEY `IX_FeedReport_Status` (`Status`,`CreatedAt`),
  KEY `IX_FeedReport_Post` (`FeedPostId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `FeedSavedPost`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `FeedSavedPost` (
  `FeedSavedPostId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FeedPostId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`FeedSavedPostId`),
  UNIQUE KEY `UX_FeedSavedPost_UserPost` (`UserId`,`FeedPostId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `HealthProblem`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `HealthProblem` (
  `HealthProblemId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Specialty` varchar(12) NOT NULL,
  `Kind` varchar(10) NOT NULL,
  `Region` varchar(30) DEFAULT NULL,
  `Side` varchar(10) DEFAULT NULL,
  `Tissue` varchar(20) DEFAULT NULL,
  `Mechanism` varchar(20) DEFAULT NULL,
  `Diagnosis` varchar(200) NOT NULL,
  `Onset` varchar(10) NOT NULL,
  `Context` varchar(12) NOT NULL,
  `AdaptiveEquipment` tinyint(1) NOT NULL DEFAULT 0,
  `StartDate` datetime(6) NOT NULL,
  `ExpectedReturn` datetime(6) DEFAULT NULL,
  `Availability` varchar(12) NOT NULL,
  `Restriction` varchar(300) DEFAULT NULL,
  `UnavailableSince` datetime(6) DEFAULT NULL,
  `TimeLossDays` int(11) NOT NULL DEFAULT 0,
  `Status` varchar(10) NOT NULL,
  `ClosedAt` datetime(6) DEFAULT NULL,
  `ClosedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`HealthProblemId`),
  KEY `IX_HealthProblem_Athlete` (`AthleteId`,`Status`),
  KEY `IX_HealthProblem_Org` (`OrganizationId`,`Status`)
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
  `ArchivedAt` datetime(6) DEFAULT NULL,
  `PendingEditorId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `PendingEditorAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`MacrocycleId`),
  KEY `IX_Macrocycle_AthleteId` (`AthleteId`),
  KEY `IX_Macrocycle_CoachId` (`CoachId`),
  KEY `IX_Macrocycle_TeamId` (`TeamId`),
  KEY `IX_Macrocycle_Athlete` (`AthleteId`,`StartDate`),
  KEY `IX_Macrocycle_Coach` (`CoachId`),
  KEY `IX_Macrocycle_Team` (`TeamId`),
  CONSTRAINT `FK_Macrocycle_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
  CONSTRAINT `FK_Macrocycle_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE,
  CONSTRAINT `FK_Macrocycle_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `MacrocycleChangeRequest`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `MacrocycleChangeRequest` (
  `MacrocycleChangeRequestId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `RequesterId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TargetKind` varchar(12) NOT NULL,
  `TargetId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `TargetLabel` varchar(120) NOT NULL,
  `Field` varchar(20) NOT NULL,
  `CurrentValue` varchar(200) DEFAULT NULL,
  `ProposedValue` varchar(200) NOT NULL,
  `ProposedLoad` double DEFAULT NULL,
  `ProposedMicroTypeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `PayloadJson` text DEFAULT NULL,
  `Reason` varchar(1000) NOT NULL,
  `Status` varchar(12) NOT NULL,
  `DecidedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `DecidedAt` datetime(6) DEFAULT NULL,
  `DecisionNote` varchar(500) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`MacrocycleChangeRequestId`),
  KEY `IX_MacrocycleChangeRequest_Macro` (`MacrocycleId`,`Status`,`UpdatedAt`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `MacrocycleComment`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `MacrocycleComment` (
  `MacrocycleCommentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ChangeRequestId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `AuthorId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Text` varchar(2000) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`MacrocycleCommentId`),
  KEY `IX_MacrocycleComment_Macro` (`MacrocycleId`,`CreatedAt`)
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
  `TeamEventId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `PlaceCode` varchar(10) DEFAULT NULL,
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

DROP TABLE IF EXISTS `ManualPayment`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `ManualPayment` (
  `ManualPaymentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `SubscriptionTypeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Period` varchar(10) NOT NULL,
  `Method` varchar(20) NOT NULL,
  `AmountInCents` bigint(20) NOT NULL,
  `Currency` varchar(3) NOT NULL,
  `PaidAt` datetime(6) NOT NULL,
  `Reference` varchar(80) DEFAULT NULL,
  `UserNote` varchar(500) DEFAULT NULL,
  `Status` varchar(12) NOT NULL,
  `SubmittedAt` datetime(6) NOT NULL,
  `ReviewedAt` datetime(6) DEFAULT NULL,
  `ReviewerId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `RejectReason` varchar(500) DEFAULT NULL,
  `AdminNote` varchar(500) DEFAULT NULL,
  `ReceivedAmountInCents` bigint(20) DEFAULT NULL,
  `ReceivedCurrency` varchar(3) DEFAULT NULL,
  `PaymentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `SubscriptionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `ActivatedUntil` datetime(6) DEFAULT NULL,
  `ExchangeRate` decimal(18,6) DEFAULT NULL,
  PRIMARY KEY (`ManualPaymentId`),
  KEY `IX_ManualPayment_User` (`UserId`,`SubmittedAt`),
  KEY `IX_ManualPayment_Status` (`Status`,`SubmittedAt`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `ManualPaymentReceipt`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `ManualPaymentReceipt` (
  `ManualPaymentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ContentType` varchar(60) NOT NULL,
  `SizeBytes` int(11) NOT NULL,
  `Data` longtext NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `StorageKey` varchar(200) DEFAULT NULL,
  PRIMARY KEY (`ManualPaymentId`)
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
  KEY `IX_Microcycle_Macro_Dates` (`MacrocycleId`,`StartDate`,`EndDate`),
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

DROP TABLE IF EXISTS `MicrocycleDayMark`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `MicrocycleDayMark` (
  `MicrocycleDayMarkId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MicrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `DayOfWeek` varchar(12) NOT NULL,
  `Kind` varchar(20) NOT NULL,
  `Note` varchar(200) DEFAULT NULL,
  `CreatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`MicrocycleDayMarkId`),
  UNIQUE KEY `UX_MicrocycleDayMark_Day` (`MicrocycleId`,`DayOfWeek`)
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
  `Title` varchar(150) DEFAULT NULL,
  `Kind` varchar(30) DEFAULT NULL,
  `CreatedAt` datetime(6) DEFAULT NULL,
  `ReadAt` datetime(6) DEFAULT NULL,
  `HiddenAt` datetime(6) DEFAULT NULL,
  `Target` varchar(200) DEFAULT NULL,
  PRIMARY KEY (`NotificationMessageId`),
  KEY `IX_NotificationMessage_NotificationTypeId` (`NotificationTypeId`),
  KEY `IX_NotificationMessage_ReceiverId` (`ReceiverId`),
  KEY `IX_NotificationMessage_SenderId` (`SenderId`),
  KEY `IX_NotificationMessage_Receiver_Inbox` (`ReceiverId`,`HiddenAt`,`ReadAt`,`CreatedAt`),
  KEY `IX_NotificationMessage_Type_Ref` (`NotificationTypeId`,`ReferenceId`),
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
INSERT INTO `NotificationType` (`NotificationTypeId`, `Name`, `Description`, `Status`, `CreatedAt`, `UpdatedAt`) VALUES ('00000000-0000-0000-0000-0000000000B3','Entrenamiento','Sesiones programadas, canceladas o pendientes',1,'2026-12-04 00:00:00.000000',NULL);
INSERT INTO `NotificationType` (`NotificationTypeId`, `Name`, `Description`, `Status`, `CreatedAt`, `UpdatedAt`) VALUES ('00000000-0000-0000-0000-0000000000B4','Evaluación','Evaluaciones asignadas o terminadas',1,'2026-12-04 00:00:00.000000',NULL);
INSERT INTO `NotificationType` (`NotificationTypeId`, `Name`, `Description`, `Status`, `CreatedAt`, `UpdatedAt`) VALUES ('00000000-0000-0000-0000-0000000000B5','Retroalimentación','El atleta terminó su sesión y dejó su retroalimentación',1,'2026-12-04 00:00:00.000000',NULL);
INSERT INTO `NotificationType` (`NotificationTypeId`, `Name`, `Description`, `Status`, `CreatedAt`, `UpdatedAt`) VALUES ('00000000-0000-0000-0000-0000000000B6','Planificación','Macrociclos y microciclos asignados o actualizados',1,'2026-12-04 00:00:00.000000',NULL);
INSERT INTO `NotificationType` (`NotificationTypeId`, `Name`, `Description`, `Status`, `CreatedAt`, `UpdatedAt`) VALUES ('00000000-0000-0000-0000-0000000000B7','Equipo','Respuestas a invitaciones y cambios del equipo',1,'2026-12-04 00:00:00.000000',NULL);
DROP TABLE IF EXISTS `Organization`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Organization` (
  `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` varchar(120) NOT NULL,
  `Kind` varchar(20) NOT NULL,
  `Country` varchar(60) DEFAULT NULL,
  `SubscriptionTypeId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CoachSeats` int(11) NOT NULL,
  `AthleteSeats` int(11) NOT NULL,
  `EndsAt` datetime(6) DEFAULT NULL,
  `Status` varchar(12) NOT NULL,
  `Notes` varchar(1000) DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  `ShortName` varchar(20) DEFAULT NULL,
  `Description` varchar(1000) DEFAULT NULL,
  `Logo` longtext DEFAULT NULL,
  `Website` varchar(300) DEFAULT NULL,
  `Social` varchar(200) DEFAULT NULL,
  `CountryCode` varchar(2) DEFAULT NULL,
  `SubdivisionCode` varchar(10) DEFAULT NULL,
  `SubdivisionName` varchar(80) DEFAULT NULL,
  `MunicipalityCode` varchar(10) DEFAULT NULL,
  `MunicipalityName` varchar(80) DEFAULT NULL,
  `City` varchar(80) DEFAULT NULL,
  `PostalCode` varchar(20) DEFAULT NULL,
  `Address` varchar(200) DEFAULT NULL,
  `ContactEmail` varchar(200) DEFAULT NULL,
  `Phone` varchar(30) DEFAULT NULL,
  `LegalName` varchar(200) DEFAULT NULL,
  `TaxIdType` varchar(40) DEFAULT NULL,
  `TaxId` varchar(40) DEFAULT NULL,
  `RegistryNumber` varchar(80) DEFAULT NULL,
  `RegistryIssuer` varchar(120) DEFAULT NULL,
  `FoundedOn` datetime(6) DEFAULT NULL,
  `RepName` varchar(120) DEFAULT NULL,
  `RepTitle` varchar(80) DEFAULT NULL,
  `RepDocType` varchar(40) DEFAULT NULL,
  `RepDocNumber` varchar(40) DEFAULT NULL,
  `AffiliationsJson` text DEFAULT NULL,
  `BiomedSeats` int(11) NOT NULL DEFAULT 5,
  PRIMARY KEY (`OrganizationId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `OrganizationMember`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `OrganizationMember` (
  `OrganizationMemberId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `Email` varchar(200) DEFAULT NULL,
  `Role` varchar(10) NOT NULL,
  `Status` varchar(10) NOT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `InvitedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `InvitedAt` datetime(6) NOT NULL,
  `JoinedAt` datetime(6) DEFAULT NULL,
  `EndedAt` datetime(6) DEFAULT NULL,
  `Specialty` varchar(12) DEFAULT NULL,
  `TeamScopeJson` text DEFAULT NULL,
  PRIMARY KEY (`OrganizationMemberId`),
  KEY `IX_OrganizationMember_Org` (`OrganizationId`,`Status`),
  KEY `IX_OrganizationMember_User` (`UserId`,`Status`),
  KEY `IX_OrganizationMember_Email` (`Email`,`Status`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `OrganizationPayment`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `OrganizationPayment` (
  `OrganizationPaymentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AmountInCents` bigint(20) NOT NULL,
  `Currency` varchar(8) NOT NULL,
  `Method` varchar(60) DEFAULT NULL,
  `Reference` varchar(120) DEFAULT NULL,
  `Notes` varchar(500) DEFAULT NULL,
  `PaidAt` datetime(6) NOT NULL,
  `PreviousEndsAt` datetime(6) DEFAULT NULL,
  `NewEndsAt` datetime(6) DEFAULT NULL,
  `RecordedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`OrganizationPaymentId`),
  KEY `IX_OrganizationPayment_Org` (`OrganizationId`,`PaidAt`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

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

DROP TABLE IF EXISTS `PaymentMethodSetting`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `PaymentMethodSetting` (
  `Key` varchar(20) NOT NULL,
  `Name` varchar(60) NOT NULL,
  `Details` varchar(1000) DEFAULT NULL,
  `Link` varchar(300) DEFAULT NULL,
  `Currency` varchar(3) NOT NULL,
  `Enabled` tinyint(1) NOT NULL,
  `SortOrder` int(11) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`Key`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

INSERT INTO `PaymentMethodSetting` (`Key`, `Name`, `Details`, `Link`, `Currency`, `Enabled`, `SortOrder`, `UpdatedAt`) VALUES ('bancolombia','Bancolombia',NULL,NULL,'COP',0,1,NULL);
INSERT INTO `PaymentMethodSetting` (`Key`, `Name`, `Details`, `Link`, `Currency`, `Enabled`, `SortOrder`, `UpdatedAt`) VALUES ('daviplata','Daviplata',NULL,NULL,'COP',0,3,NULL);
INSERT INTO `PaymentMethodSetting` (`Key`, `Name`, `Details`, `Link`, `Currency`, `Enabled`, `SortOrder`, `UpdatedAt`) VALUES ('nequi','Nequi',NULL,NULL,'COP',0,2,NULL);
INSERT INTO `PaymentMethodSetting` (`Key`, `Name`, `Details`, `Link`, `Currency`, `Enabled`, `SortOrder`, `UpdatedAt`) VALUES ('paypal','PayPal',NULL,NULL,'USD',0,4,NULL);
INSERT INTO `PaymentMethodSetting` (`Key`, `Name`, `Details`, `Link`, `Currency`, `Enabled`, `SortOrder`, `UpdatedAt`) VALUES ('wise','Wise',NULL,NULL,'USD',0,5,NULL);
DROP TABLE IF EXISTS `PlanningTypeName`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `PlanningTypeName` (
  `PlanningTypeNameId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Kind` varchar(10) NOT NULL,
  `TypeKey` varchar(30) NOT NULL,
  `Name` varchar(60) NOT NULL,
  `Description` varchar(300) DEFAULT NULL,
  `UpdatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`PlanningTypeNameId`),
  UNIQUE KEY `IX_PlanningTypeName_Kind_Key` (`Kind`,`TypeKey`)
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

DROP TABLE IF EXISTS `ProfileVerification`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `ProfileVerification` (
  `ProfileVerificationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Role` varchar(12) NOT NULL,
  `Status` varchar(12) NOT NULL,
  `FullName` varchar(120) NOT NULL,
  `BirthDate` datetime(6) DEFAULT NULL,
  `DocumentType` varchar(20) NOT NULL,
  `DocumentLast4` varchar(8) NOT NULL,
  `Category` varchar(10) DEFAULT NULL,
  `Club` varchar(120) DEFAULT NULL,
  `ProofKind` varchar(30) NOT NULL,
  `EndorserCoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `EndorsementStatus` varchar(10) DEFAULT NULL,
  `EndorsedAt` datetime(6) DEFAULT NULL,
  `ConsentAt` datetime(6) NOT NULL,
  `SubmittedAt` datetime(6) NOT NULL,
  `ReviewedAt` datetime(6) DEFAULT NULL,
  `ReviewerId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `ReviewNote` varchar(500) DEFAULT NULL,
  `ChecksJson` text DEFAULT NULL,
  PRIMARY KEY (`ProfileVerificationId`),
  KEY `IX_ProfileVerification_User` (`UserId`,`SubmittedAt`),
  KEY `IX_ProfileVerification_Status` (`Status`,`SubmittedAt`),
  KEY `IX_ProfileVerification_Endorser` (`EndorserCoachId`,`EndorsementStatus`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `ProfileVerificationFile`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `ProfileVerificationFile` (
  `ProfileVerificationFileId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ProfileVerificationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Kind` varchar(12) NOT NULL,
  `ContentType` varchar(60) NOT NULL,
  `SizeBytes` int(11) NOT NULL,
  `Data` longtext NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `StorageKey` varchar(200) DEFAULT NULL,
  PRIMARY KEY (`ProfileVerificationFileId`),
  KEY `IX_ProfileVerificationFile_Verification` (`ProfileVerificationId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `Quiz`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `Quiz` (
  `QuizId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `Title` varchar(150) NOT NULL,
  `Description` varchar(1000) DEFAULT NULL,
  `PassPercent` int(11) NOT NULL DEFAULT 70,
  `ShuffleQuestions` tinyint(1) NOT NULL DEFAULT 0,
  `ShuffleOptions` tinyint(1) NOT NULL DEFAULT 0,
  `IsArchived` tinyint(1) NOT NULL DEFAULT 0,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`QuizId`),
  KEY `IX_Quiz_Coach` (`CoachId`,`IsArchived`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `QuizAttempt`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `QuizAttempt` (
  `QuizAttemptId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `QuizId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `SessionPartId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `StartedAt` datetime(6) NOT NULL,
  `SubmittedAt` datetime(6) DEFAULT NULL,
  `Score` double NOT NULL DEFAULT 0,
  `MaxScore` double NOT NULL DEFAULT 0,
  `Percent` double NOT NULL DEFAULT 0,
  `Status` varchar(20) NOT NULL,
  `AnswersJson` text NOT NULL,
  `GradedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `GradedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`QuizAttemptId`),
  KEY `IX_QuizAttempt_Quiz` (`QuizId`,`SubmittedAt`),
  KEY `IX_QuizAttempt_Athlete_Part` (`AthleteId`,`SessionPartId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `QuizItem`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `QuizItem` (
  `QuizItemId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `QuizId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Order` int(11) NOT NULL,
  `Points` double NOT NULL DEFAULT 1,
  `SourceId` varchar(60) DEFAULT NULL,
  `Type` varchar(20) NOT NULL,
  `Topic` varchar(80) DEFAULT NULL,
  `RuleRef` varchar(40) DEFAULT NULL,
  `Text` text NOT NULL,
  `OptionsJson` text NOT NULL,
  `Explanation` text DEFAULT NULL,
  PRIMARY KEY (`QuizItemId`),
  KEY `IX_QuizItem_Quiz` (`QuizId`,`Order`),
  CONSTRAINT `FK_QuizItem_Quiz` FOREIGN KEY (`QuizId`) REFERENCES `Quiz` (`QuizId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `RankingClaim`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `RankingClaim` (
  `RankingClaimId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `RankingEntryId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `RankingPublicationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Status` varchar(10) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `ResolvedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`RankingClaimId`),
  KEY `IX_RankingClaim_Status` (`Status`,`CreatedAt`),
  KEY `IX_RankingClaim_User` (`UserId`,`RankingPublicationId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `RankingEntry`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `RankingEntry` (
  `RankingEntryId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `RankingPublicationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Position` int(11) NOT NULL,
  `Name` varchar(200) NOT NULL,
  `CountryCode` varchar(2) DEFAULT NULL,
  `CountryText` varchar(80) DEFAULT NULL,
  `Region` varchar(120) DEFAULT NULL,
  `Points` decimal(10,2) DEFAULT NULL,
  `LinkedUserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `LinkDismissed` tinyint(1) NOT NULL DEFAULT 0,
  `SortOrder` int(11) NOT NULL,
  PRIMARY KEY (`RankingEntryId`),
  KEY `IX_RankingEntry_Publication` (`RankingPublicationId`,`Position`),
  KEY `IX_RankingEntry_User` (`LinkedUserId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `RankingPublication`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `RankingPublication` (
  `RankingPublicationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Scope` varchar(10) NOT NULL,
  `CountryCode` varchar(2) NOT NULL DEFAULT '',
  `Event` varchar(20) NOT NULL,
  `Branch` varchar(12) NOT NULL,
  `RankingDate` datetime(6) NOT NULL,
  `Source` varchar(150) NOT NULL,
  `SourceUrl` varchar(500) DEFAULT NULL,
  `Status` varchar(12) NOT NULL,
  `PublishedAt` datetime(6) DEFAULT NULL,
  `CreatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`RankingPublicationId`),
  UNIQUE KEY `UX_RankingPublication_List` (`Scope`,`CountryCode`,`Event`,`Branch`,`RankingDate`)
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

DROP TABLE IF EXISTS `ReminderLog`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `ReminderLog` (
  `ReminderLogId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Kind` varchar(20) NOT NULL,
  `RefKey` varchar(60) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`ReminderLogId`),
  UNIQUE KEY `UX_ReminderLog` (`UserId`,`Kind`,`RefKey`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `ReportTemplate`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `ReportTemplate` (
  `ReportTemplateId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` varchar(120) NOT NULL,
  `Description` varchar(300) DEFAULT NULL,
  `IsDefault` tinyint(1) NOT NULL DEFAULT 0,
  `ComponentsJson` text NOT NULL,
  `UpdatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`ReportTemplateId`)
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
INSERT INTO `Rol` (`RolId`, `Description`) VALUES ('00000000-0000-0000-0000-000000000005','Moderador');
INSERT INTO `Rol` (`RolId`, `Description`) VALUES ('00000000-0000-0000-0000-000000000006','Entidad');
INSERT INTO `Rol` (`RolId`, `Description`) VALUES ('00000000-0000-0000-0000-000000000007','Equipo biomédico');
DROP TABLE IF EXISTS `RuleQuestion`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `RuleQuestion` (
  `RuleQuestionId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `OwnerId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Type` varchar(20) NOT NULL,
  `Topic` varchar(80) NOT NULL,
  `Difficulty` int(11) NOT NULL DEFAULT 1,
  `RuleRef` varchar(40) DEFAULT NULL,
  `Text` text NOT NULL,
  `OptionsJson` text NOT NULL,
  `Explanation` text DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`RuleQuestionId`),
  KEY `IX_RuleQuestion_Owner` (`OwnerId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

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
  `HandMode` varchar(10) DEFAULT NULL,
  `Hand` varchar(10) DEFAULT NULL,
  `TemplateId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `TemplateName` varchar(120) DEFAULT NULL,
  `PlanJson` text DEFAULT NULL,
  PRIMARY KEY (`SaremasEvaluationId`),
  KEY `IX_SaremasEvaluation_CoachId` (`CoachId`),
  KEY `IX_SaremasEvaluation_TeamId` (`TeamId`),
  CONSTRAINT `FK_SaremasEvaluation_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
  CONSTRAINT `FK_SaremasEvaluation_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `SaremasTemplate`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `SaremasTemplate` (
  `SaremasTemplateId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` varchar(120) NOT NULL,
  `Description` varchar(500) DEFAULT NULL,
  `PlanJson` text NOT NULL,
  `IsArchived` tinyint(1) NOT NULL DEFAULT 0,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`SaremasTemplateId`),
  KEY `IX_SaremasTemplate_Coach` (`CoachId`,`IsArchived`)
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
  `Hand` varchar(10) DEFAULT NULL,
  `PositionX` double DEFAULT NULL,
  `PositionY` double DEFAULT NULL,
  `ScoreValue` double DEFAULT NULL,
  PRIMARY KEY (`SaremasThrowId`),
  KEY `IX_SaremasThrow_AthleteId` (`AthleteId`),
  KEY `IX_SaremasThrow_SaremasEvalId` (`SaremasEvalId`),
  KEY `IX_SaremasThrow_Eval_Athlete` (`SaremasEvalId`,`AthleteId`),
  CONSTRAINT `FK_SaremasThrow_SaremasEvaluation_SaremasEvalId` FOREIGN KEY (`SaremasEvalId`) REFERENCES `SaremasEvaluation` (`SaremasEvaluationId`) ON DELETE CASCADE,
  CONSTRAINT `FK_SaremasThrow_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `SecurityMigration`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `SecurityMigration` (
  `Name` varchar(80) NOT NULL,
  `AppliedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`Name`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

INSERT INTO `SecurityMigration` (`Name`, `AppliedAt`) VALUES ('force-change-boccia123','2026-12-29 20:05:29.646010');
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
  `QuizId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `PlayOrder` int(11) DEFAULT NULL,
  `AthleteRpe` int(11) DEFAULT NULL,
  `RpeAt` datetime(6) DEFAULT NULL,
  `PhotoEvidence` varchar(500) DEFAULT NULL,
  `AthleteScore` int(11) DEFAULT NULL,
  `CoachRpe` int(11) DEFAULT NULL,
  `CoachScore` int(11) DEFAULT NULL,
  `CoachNote` varchar(500) DEFAULT NULL,
  `CoachRatedAt` datetime(6) DEFAULT NULL,
  `CoachRatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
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
  `Modality` varchar(15) DEFAULT NULL,
  `Box` int(11) DEFAULT NULL,
  `BallColor` varchar(10) DEFAULT NULL,
  `Distance` varchar(10) DEFAULT NULL,
  `RightHandPercent` int(11) DEFAULT NULL,
  `Hits` int(11) DEFAULT NULL,
  `Meters` double DEFAULT NULL,
  `CoachHits` int(11) DEFAULT NULL,
  `CoachHitsAt` datetime(6) DEFAULT NULL,
  `SetGroupId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `SetIndex` int(11) DEFAULT NULL,
  `SetCount` int(11) DEFAULT NULL,
  `SetSize` int(11) DEFAULT NULL,
  `GoalMode` varchar(12) DEFAULT NULL,
  `MinHits` int(11) DEFAULT NULL,
  `TargetHits` int(11) DEFAULT NULL,
  `PlannedThrows` int(11) DEFAULT NULL,
  `JackX` int(11) DEFAULT NULL,
  `JackY` int(11) DEFAULT NULL,
  `PlayJson` text DEFAULT NULL,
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
  `Audience` varchar(16) DEFAULT NULL,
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
  `Level` varchar(12) DEFAULT NULL,
  `OrganizationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CountryCode` varchar(2) DEFAULT NULL,
  `SubdivisionCode` varchar(10) DEFAULT NULL,
  `MunicipalityCode` varchar(10) DEFAULT NULL,
  `City` varchar(100) DEFAULT NULL,
  PRIMARY KEY (`TeamId`),
  KEY `IX_Team_CoachId` (`CoachId`),
  KEY `IX_Team_Geo` (`CountryCode`,`SubdivisionCode`),
  CONSTRAINT `FK_Team_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `TeamEmailInvitation`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `TeamEmailInvitation` (
  `TeamEmailInvitationId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Email` varchar(150) NOT NULL,
  `Name` varchar(100) DEFAULT NULL,
  `Message` varchar(300) DEFAULT NULL,
  `Token` varchar(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `ExpiresAt` datetime(6) NOT NULL,
  `LastSentAt` datetime(6) NOT NULL,
  `SentCount` int(11) NOT NULL DEFAULT 1,
  `ClaimedAt` datetime(6) DEFAULT NULL,
  `ClaimedUserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CancelledAt` datetime(6) DEFAULT NULL,
  `Role` varchar(10) NOT NULL DEFAULT 'athlete',
  PRIMARY KEY (`TeamEmailInvitationId`),
  UNIQUE KEY `UX_TeamEmailInvitation_Token` (`Token`),
  KEY `IX_TeamEmailInvitation_Email` (`Email`,`ClaimedAt`),
  KEY `IX_TeamEmailInvitation_Team` (`TeamId`,`ClaimedAt`),
  KEY `IX_TeamEmailInvitation_Coach` (`CoachId`,`LastSentAt`),
  KEY `IX_TeamEmailInvitation_ClaimedUser` (`ClaimedUserId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `TeamMacrocycle`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `TeamMacrocycle` (
  `TeamMacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` varchar(150) NOT NULL,
  `StartDate` datetime(6) NOT NULL,
  `EndDate` datetime(6) NOT NULL,
  `Notes` varchar(1000) DEFAULT NULL,
  `PlanningModel` varchar(20) DEFAULT NULL,
  `AthleteIdsJson` text NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `UpdatedAt` datetime(6) DEFAULT NULL,
  `GeneratedAt` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`TeamMacrocycleId`),
  KEY `IX_TeamMacrocycle_Team` (`TeamId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `TeamMacrocycleEvent`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `TeamMacrocycleEvent` (
  `TeamMacrocycleEventId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TeamMacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Name` varchar(150) NOT NULL,
  `Type` varchar(30) NOT NULL,
  `Level` varchar(20) DEFAULT NULL,
  `StartDate` datetime(6) NOT NULL,
  `EndDate` datetime(6) NOT NULL,
  `Location` varchar(200) DEFAULT NULL,
  `Notes` varchar(1000) DEFAULT NULL,
  `AthleteIdsJson` text NOT NULL,
  `PlaceCode` varchar(10) DEFAULT NULL,
  PRIMARY KEY (`TeamMacrocycleEventId`),
  KEY `IX_TeamMacrocycleEvent_Team` (`TeamMacrocycleId`),
  CONSTRAINT `FK_TeamMacrocycleEvent_TeamMacrocycle` FOREIGN KEY (`TeamMacrocycleId`) REFERENCES `TeamMacrocycle` (`TeamMacrocycleId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `TeamMacrocycleLink`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `TeamMacrocycleLink` (
  `TeamMacrocycleLinkId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TeamMacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `AthleteId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `MacrocycleId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `SyncedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`TeamMacrocycleLinkId`),
  UNIQUE KEY `IX_TeamMacrocycleLink_Athlete` (`TeamMacrocycleId`,`AthleteId`),
  CONSTRAINT `FK_TeamMacrocycleLink_TeamMacrocycle` FOREIGN KEY (`TeamMacrocycleId`) REFERENCES `TeamMacrocycle` (`TeamMacrocycleId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `TeamTrainingSettings`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `TeamTrainingSettings` (
  `TeamId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `RequireLocation` tinyint(1) NOT NULL DEFAULT 0,
  `VenueName` varchar(150) DEFAULT NULL,
  `VenueLatitude` double DEFAULT NULL,
  `VenueLongitude` double DEFAULT NULL,
  `VenueRadiusMeters` int(11) NOT NULL DEFAULT 150,
  `RequirePhotos` tinyint(1) NOT NULL DEFAULT 0,
  `MinPhotos` int(11) NOT NULL DEFAULT 1,
  `EnforcePace` tinyint(1) NOT NULL DEFAULT 1,
  `UpdatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  `ThrowsPerSet` int(11) DEFAULT NULL,
  PRIMARY KEY (`TeamId`)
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
  KEY `IX_TeamUser_User_Team` (`UserId`,`TeamId`,`Status`),
  CONSTRAINT `FK_TeamUser_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
  CONSTRAINT `FK_TeamUser_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `TechnicalNameOverride`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `TechnicalNameOverride` (
  `TechnicalNameOverrideId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ComponentKey` varchar(30) NOT NULL,
  `Code` varchar(20) NOT NULL,
  `Name` varchar(80) NOT NULL,
  `UpdatedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`TechnicalNameOverrideId`),
  UNIQUE KEY `IX_TechnicalNameOverride_Key_Code` (`ComponentKey`,`Code`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `TicketAttachment`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `TicketAttachment` (
  `AttachmentId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TicketId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `TicketMessageId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `FileName` varchar(200) NOT NULL,
  `ContentType` varchar(50) NOT NULL,
  `SizeBytes` bigint(20) NOT NULL,
  `DataBase64` longtext NOT NULL,
  `UploadedById` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `StorageKey` varchar(200) DEFAULT NULL,
  PRIMARY KEY (`AttachmentId`),
  KEY `IX_TicketAttachment_TicketId` (`TicketId`),
  KEY `IX_TicketAttachment_TicketMessageId` (`TicketMessageId`)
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
  `StartLatitude` double DEFAULT NULL,
  `StartLongitude` double DEFAULT NULL,
  `StartDistanceMeters` double DEFAULT NULL,
  `AthleteRpe` int(11) DEFAULT NULL,
  `StartFatigueRpe` int(11) DEFAULT NULL,
  `PlannedRpe` int(11) DEFAULT NULL,
  `PlannedRpeAt` datetime(6) DEFAULT NULL,
  `StartedByCoachId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci DEFAULT NULL,
  `StartWellbeing` int(11) DEFAULT NULL,
  `EndFatigueRpe` int(11) DEFAULT NULL,
  `EndWellbeing` int(11) DEFAULT NULL,
  `AssistantStartFatigue` int(11) DEFAULT NULL,
  `AssistantStartWellbeing` int(11) DEFAULT NULL,
  `AssistantEndFatigue` int(11) DEFAULT NULL,
  `AssistantEndWellbeing` int(11) DEFAULT NULL,
  `PausedAt` datetime(6) DEFAULT NULL,
  `PausedSeconds` int(11) NOT NULL DEFAULT 0,
  `Sequence` int(11) DEFAULT NULL,
  `ScheduledTime` varchar(5) DEFAULT NULL,
  `AthleteSatisfaction` int(11) DEFAULT NULL,
  `AthleteFeedback` text DEFAULT NULL,
  `FeedbackAt` datetime(6) DEFAULT NULL,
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
  `FailedLoginCount` int(11) NOT NULL DEFAULT 0,
  `LockoutUntil` datetime(6) DEFAULT NULL,
  `VerifiedAt` datetime(6) DEFAULT NULL,
  `VerifiedRole` varchar(12) DEFAULT NULL,
  `VerifiedSummary` varchar(200) DEFAULT NULL,
  `TermsAcceptedAt` datetime(6) DEFAULT NULL,
  `TimeZone` varchar(60) DEFAULT NULL,
  `Language` varchar(5) DEFAULT NULL,
  `BirthDate` datetime(6) DEFAULT NULL,
  `Gender` varchar(10) DEFAULT NULL,
  `DocumentType` varchar(5) DEFAULT NULL,
  `Phone` varchar(30) DEFAULT NULL,
  `EmergencyContactName` varchar(100) DEFAULT NULL,
  `EmergencyContactPhone` varchar(30) DEFAULT NULL,
  `DominantHand` varchar(10) DEFAULT NULL,
  `SportAssistant` varchar(100) DEFAULT NULL,
  `Club` varchar(120) DEFAULT NULL,
  `HeightCm` double DEFAULT NULL,
  `WeightKg` double DEFAULT NULL,
  `ShirtSize` varchar(10) DEFAULT NULL,
  `JacketSize` varchar(10) DEFAULT NULL,
  `PantsSize` varchar(10) DEFAULT NULL,
  `ShoeSize` varchar(6) DEFAULT NULL,
  `SizeNotes` varchar(300) DEFAULT NULL,
  `CountryCode` varchar(2) DEFAULT NULL,
  `SubdivisionCode` varchar(10) DEFAULT NULL,
  `MunicipalityCode` varchar(10) DEFAULT NULL,
  `City` varchar(100) DEFAULT NULL,
  PRIMARY KEY (`UserId`),
  KEY `IX_User_Geo` (`CountryCode`,`SubdivisionCode`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `UserBlock`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `UserBlock` (
  `UserBlockId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `BlockerId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `BlockedId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`UserBlockId`),
  UNIQUE KEY `UX_UserBlock_Pair` (`BlockerId`,`BlockedId`),
  KEY `IX_UserBlock_Blocked` (`BlockedId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `UserFollow`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `UserFollow` (
  `UserFollowId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FollowerId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `FollowedId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  PRIMARY KEY (`UserFollowId`),
  UNIQUE KEY `UX_UserFollow_Pair` (`FollowerId`,`FollowedId`),
  KEY `IX_UserFollow_Followed` (`FollowedId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `UserPushToken`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `UserPushToken` (
  `UserPushTokenId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `Token` varchar(512) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `Platform` varchar(10) NOT NULL,
  `CreatedAt` datetime(6) NOT NULL,
  `LastSeenAt` datetime(6) NOT NULL,
  PRIMARY KEY (`UserPushTokenId`),
  UNIQUE KEY `UX_UserPushToken_Token` (`Token`),
  KEY `IX_UserPushToken_User` (`UserId`,`LastSeenAt`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

DROP TABLE IF EXISTS `UserReminderSetting`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `UserReminderSetting` (
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `SessionReminders` tinyint(1) NOT NULL DEFAULT 1,
  `WellnessReminders` tinyint(1) NOT NULL DEFAULT 1,
  `WellnessHour` int(11) NOT NULL DEFAULT 7,
  `UpdatedAt` datetime(6) DEFAULT NULL,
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

DROP TABLE IF EXISTS `UserSignature`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `UserSignature` (
  `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `ContentType` varchar(20) NOT NULL,
  `ImageBase64` longtext NOT NULL,
  `UpdatedAt` datetime(6) NOT NULL,
  `StorageKey` varchar(200) DEFAULT NULL,
  PRIMARY KEY (`UserId`)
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

