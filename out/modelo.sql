ALTER DATABASE CHARACTER SET utf8mb4;


CREATE TABLE `AdminAuditLog` (
    `AdminAuditLogId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ActorId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Method` varchar(8) CHARACTER SET utf8mb4 NOT NULL,
    `Path` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
    `Query` varchar(300) CHARACTER SET utf8mb4 NULL,
    `StatusCode` int NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_AdminAuditLog` PRIMARY KEY (`AdminAuditLogId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `Announcement` (
    `AnnouncementId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Title` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Message` text CHARACTER SET utf8mb4 NOT NULL,
    `Audience` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
    `OrganizationId` char(36) COLLATE ascii_general_ci NULL,
    `SendEmail` tinyint(1) NOT NULL,
    `SentById` char(36) COLLATE ascii_general_ci NOT NULL,
    `Recipients` int NOT NULL,
    `EmailsSent` int NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_Announcement` PRIMARY KEY (`AnnouncementId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `AthleteAchievement` (
    `AthleteAchievementId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Tournament` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `EventDate` datetime(6) NOT NULL,
    `Level` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Location` varchar(150) CHARACTER SET utf8mb4 NULL,
    `PlaceCode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Category` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Modality` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Medal` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Position` int NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NULL,
    `CoachName` varchar(150) CHARACTER SET utf8mb4 NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NULL,
    `TeamName` varchar(150) CHARACTER SET utf8mb4 NULL,
    `Notes` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_AthleteAchievement` PRIMARY KEY (`AthleteAchievementId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `AthleteAchievementCoach` (
    `AthleteAchievementCoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteAchievementId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NULL,
    `CoachName` varchar(150) CHARACTER SET utf8mb4 NULL,
    `TeamName` varchar(150) CHARACTER SET utf8mb4 NULL,
    `ShowOnProfile` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_AthleteAchievementCoach` PRIMARY KEY (`AthleteAchievementCoachId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `AthleteAvailability` (
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `DaysJson` longtext CHARACTER SET utf8mb4 NOT NULL,
    `Notes` varchar(300) CHARACTER SET utf8mb4 NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_AthleteAvailability` PRIMARY KEY (`AthleteId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `AthleteThrowTimeTest` (
    `AthleteThrowTimeTestId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NULL,
    `TestDate` datetime(6) NOT NULL,
    `ThrowsJson` text CHARACTER SET utf8mb4 NOT NULL,
    `SetupAverage` double NOT NULL,
    `GestureAverage` double NOT NULL,
    `CollectAverage` double NOT NULL,
    `SecondsPerBall` double NOT NULL,
    `Notes` varchar(500) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_AthleteThrowTimeTest` PRIMARY KEY (`AthleteThrowTimeTestId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `AthleteVpm` (
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `BaseVpm` int NOT NULL,
    `UpdatedById` char(36) COLLATE ascii_general_ci NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    `SecondsPerBall` double NULL,
    `SessionMinutes` int NULL,
    `PhysicalMinutes` int NULL,
    `TheoryMinutes` int NULL,
    `PsychologyMinutes` int NULL,
    `VpmSource` varchar(10) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_AthleteVpm` PRIMARY KEY (`AthleteId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `BankBlock` (
    `BankBlockId` char(36) COLLATE ascii_general_ci NOT NULL,
    `OwnerId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Key` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Name` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
    `Order` int NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_BankBlock` PRIMARY KEY (`BankBlockId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `BankExercise` (
    `BankExerciseId` char(36) COLLATE ascii_general_ci NOT NULL,
    `OwnerId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NULL,
    `ComponentKey` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Code` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Name` varchar(80) CHARACTER SET utf8mb4 NOT NULL,
    `Objective` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Description` varchar(2000) CHARACTER SET utf8mb4 NULL,
    `Method` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Modalities` varchar(60) CHARACTER SET utf8mb4 NULL,
    `Categories` varchar(30) CHARACTER SET utf8mb4 NULL,
    `Level` varchar(15) CHARACTER SET utf8mb4 NOT NULL,
    `DefaultThrows` int NULL,
    `ThrowsPerSet` int NULL,
    `GoalMode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `MinHitsPerSet` int NULL,
    `TargetHits` int NULL,
    `Modality` varchar(15) CHARACTER SET utf8mb4 NULL,
    `Box` int NULL,
    `Distance` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Meters` double NULL,
    `JackX` int NULL,
    `JackY` int NULL,
    `Visibility` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `PlayJson` longtext CHARACTER SET utf8mb4 NULL,
    `BaseKey` varchar(40) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    `DeletedAt` datetime(6) NULL,
    CONSTRAINT `PK_BankExercise` PRIMARY KEY (`BankExerciseId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `BiomedConsent` (
    `BiomedConsentId` char(36) COLLATE ascii_general_ci NOT NULL,
    `OrganizationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ProfessionalId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Status` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `DecidedAt` datetime(6) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_BiomedConsent` PRIMARY KEY (`BiomedConsentId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `BocciaBall` (
    `BocciaBallId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Color` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Name` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `Notes` varchar(200) CHARACTER SET utf8mb4 NULL,
    `Selected` tinyint(1) NOT NULL,
    `Brand` varchar(60) CHARACTER SET utf8mb4 NULL,
    `Model` varchar(60) CHARACTER SET utf8mb4 NULL,
    `Hardness` varchar(12) CHARACTER SET utf8mb4 NULL,
    `WeightG` double NULL,
    `Cover` varchar(12) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_BocciaBall` PRIMARY KEY (`BocciaBallId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `BocciaBallChange` (
    `BocciaBallChangeId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `BocciaBallId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Kind` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `BallName` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `Color` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Detail` varchar(140) CHARACTER SET utf8mb4 NULL,
    `ChangedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_BocciaBallChange` PRIMARY KEY (`BocciaBallChangeId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `CaseSequence` (
    `Prefix` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Year` int NOT NULL,
    `LastValue` int NOT NULL,
    CONSTRAINT `PK_CaseSequence` PRIMARY KEY (`Prefix`, `Year`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `ClinicalBackground` (
    `ClinicalBackgroundId` char(36) COLLATE ascii_general_ci NOT NULL,
    `OrganizationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Conditions` longtext CHARACTER SET utf8mb4 NULL,
    `Surgeries` longtext CHARACTER SET utf8mb4 NULL,
    `Allergies` longtext CHARACTER SET utf8mb4 NULL,
    `Medications` longtext CHARACTER SET utf8mb4 NULL,
    `Notes` longtext CHARACTER SET utf8mb4 NULL,
    `UpdatedById` char(36) COLLATE ascii_general_ci NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_ClinicalBackground` PRIMARY KEY (`ClinicalBackgroundId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `ClinicalNote` (
    `ClinicalNoteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `OrganizationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AuthorId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Specialty` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `Type` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `HealthProblemId` char(36) COLLATE ascii_general_ci NULL,
    `Subjective` longtext CHARACTER SET utf8mb4 NULL,
    `Objective` longtext CHARACTER SET utf8mb4 NULL,
    `Plan` longtext CHARACTER SET utf8mb4 NULL,
    `NextControl` datetime(6) NULL,
    `Visibility` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_ClinicalNote` PRIMARY KEY (`ClinicalNoteId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `CoachActivity` (
    `CoachActivityId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NULL,
    `Title` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Type` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `StartAt` datetime(6) NOT NULL,
    `EndAt` datetime(6) NOT NULL,
    `AllDay` tinyint(1) NOT NULL,
    `Location` varchar(200) CHARACTER SET utf8mb4 NULL,
    `Notes` varchar(2000) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_CoachActivity` PRIMARY KEY (`CoachActivityId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `CoachMesocycleDistribution` (
    `CoachMesocycleDistributionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MesocycleType` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `FisicaGeneral` double NOT NULL,
    `FisicaEspecial` double NOT NULL,
    `Tecnica` double NOT NULL,
    `Tactica` double NOT NULL,
    `Teorica` double NOT NULL,
    `Psicologica` double NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_CoachMesocycleDistribution` PRIMARY KEY (`CoachMesocycleDistributionId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `CoachMicroTemplate` (
    `CoachMicroTemplateId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TypeKey` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Json` longtext CHARACTER SET utf8mb4 NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_CoachMicroTemplate` PRIMARY KEY (`CoachMicroTemplateId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `CommunityProfile` (
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Headline` varchar(120) CHARACTER SET utf8mb4 NULL,
    `Bio` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `YearsExperience` int NULL,
    `Education` varchar(120) CHARACTER SET utf8mb4 NULL,
    `Languages` varchar(120) CHARACTER SET utf8mb4 NULL,
    `OtherRoles` varchar(120) CHARACTER SET utf8mb4 NULL,
    `Visibility` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `AthletesVisibility` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_CommunityProfile` PRIMARY KEY (`UserId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `CommunityProfileItem` (
    `CommunityProfileItemId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Kind` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `Category` varchar(16) CHARACTER SET utf8mb4 NULL,
    `Title` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Organization` varchar(150) CHARACTER SET utf8mb4 NULL,
    `Place` varchar(120) CHARACTER SET utf8mb4 NULL,
    `StartYear` int NULL,
    `EndYear` int NULL,
    `Description` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Visibility` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_CommunityProfileItem` PRIMARY KEY (`CommunityProfileItemId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `Competition` (
    `CompetitionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `Level` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Category` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Modality` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Location` varchar(150) CHARACTER SET utf8mb4 NULL,
    `PlaceCode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `StartDate` datetime(6) NOT NULL,
    `EndDate` datetime(6) NULL,
    `Notes` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Status` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedById` char(36) COLLATE ascii_general_ci NOT NULL,
    `OrganizationId` char(36) COLLATE ascii_general_ci NULL,
    `ResultsPending` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_Competition` PRIMARY KEY (`CompetitionId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `CompetitionAthlete` (
    `CompetitionAthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CompetitionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Medal` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Position` int NULL,
    `AchievementId` char(36) COLLATE ascii_general_ci NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_CompetitionAthlete` PRIMARY KEY (`CompetitionAthleteId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `CompetitionEntry` (
    `CompetitionEntryId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CompetitionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Event` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Branch` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `Delegation` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Position` int NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_CompetitionEntry` PRIMARY KEY (`CompetitionEntryId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `CompetitionEntryMember` (
    `CompetitionEntryMemberId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CompetitionEntryId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CompetitionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `LinkedUserId` char(36) COLLATE ascii_general_ci NULL,
    `FirstName` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
    `LastName` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
    `SortOrder` int NOT NULL,
    `AchievementId` char(36) COLLATE ascii_general_ci NULL,
    CONSTRAINT `PK_CompetitionEntryMember` PRIMARY KEY (`CompetitionEntryMemberId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `CompetitionGuest` (
    `CompetitionGuestId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CompetitionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FirstName` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
    `LastName` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
    `Category` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Email` varchar(256) CHARACTER SET utf8mb4 NULL,
    `CreatedById` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `LinkedUserId` char(36) COLLATE ascii_general_ci NULL,
    `LinkedAt` datetime(6) NULL,
    CONSTRAINT `PK_CompetitionGuest` PRIMARY KEY (`CompetitionGuestId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `CompetitionMatch` (
    `CompetitionMatchId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CompetitionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `SourceKind` varchar(8) CHARACTER SET utf8mb4 NOT NULL,
    `SourceId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CandidateUserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `SameCategory` tinyint(1) NOT NULL,
    `Status` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `DecidedById` char(36) COLLATE ascii_general_ci NULL,
    `DecidedAt` datetime(6) NULL,
    CONSTRAINT `PK_CompetitionMatch` PRIMARY KEY (`CompetitionMatchId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `DataShare` (
    `DataShareId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `RecipientCoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `OwnerCoachId` char(36) COLLATE ascii_general_ci NULL,
    `RequestedById` char(36) COLLATE ascii_general_ci NOT NULL,
    `Initiator` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `Scopes` varchar(80) CHARACTER SET utf8mb4 NOT NULL,
    `Mode` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `DurationDays` int NULL,
    `ExpiresAt` datetime(6) NULL,
    `ItemsJson` longtext CHARACTER SET utf8mb4 NULL,
    `Message` varchar(300) CHARACTER SET utf8mb4 NULL,
    `Status` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `DecidedAt` datetime(6) NULL,
    `RevokedAt` datetime(6) NULL,
    `RevokedById` char(36) COLLATE ascii_general_ci NULL,
    CONSTRAINT `PK_DataShare` PRIMARY KEY (`DataShareId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `DoubleLoadRequest` (
    `DoubleLoadRequestId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Date` datetime(6) NOT NULL,
    `RequesterId` char(36) COLLATE ascii_general_ci NOT NULL,
    `RequesterTeamId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MicrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `NationalTeamId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Reason` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Status` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `DecidedById` char(36) COLLATE ascii_general_ci NULL,
    `DecidedAt` datetime(6) NULL,
    `DecisionNote` varchar(500) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_DoubleLoadRequest` PRIMARY KEY (`DoubleLoadRequestId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `FeatureAvailability` (
    `FeatureKey` varchar(80) CHARACTER SET utf8mb4 NOT NULL,
    `Available` tinyint(1) NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    `UpdatedById` char(36) COLLATE ascii_general_ci NULL,
    CONSTRAINT `PK_FeatureAvailability` PRIMARY KEY (`FeatureKey`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `FeedComment` (
    `FeedCommentId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedPostId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AuthorId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ParentCommentId` char(36) COLLATE ascii_general_ci NULL,
    `ReplyToUserId` char(36) COLLATE ascii_general_ci NULL,
    `Text` varchar(2000) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `DeletedAt` datetime(6) NULL,
    `HiddenAt` datetime(6) NULL,
    `HiddenReason` varchar(300) CHARACTER SET utf8mb4 NULL,
    `ReportCount` int NOT NULL,
    CONSTRAINT `PK_FeedComment` PRIMARY KEY (`FeedCommentId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `FeedCommentReaction` (
    `FeedCommentReactionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedCommentId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Kind` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_FeedCommentReaction` PRIMARY KEY (`FeedCommentReactionId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `FeedCommentReport` (
    `FeedCommentReportId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedCommentId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedPostId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ReporterId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Reason` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Details` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Status` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `ResolvedById` char(36) COLLATE ascii_general_ci NULL,
    `ResolvedAt` datetime(6) NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_FeedCommentReport` PRIMARY KEY (`FeedCommentReportId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `FeedMention` (
    `FeedMentionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedPostId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedCommentId` char(36) COLLATE ascii_general_ci NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` varchar(120) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_FeedMention` PRIMARY KEY (`FeedMentionId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `FeedModerationLog` (
    `FeedModerationLogId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedPostId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedCommentId` char(36) COLLATE ascii_general_ci NULL,
    `ModeratorId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Action` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `Reason` varchar(24) CHARACTER SET utf8mb4 NULL,
    `Note` varchar(300) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_FeedModerationLog` PRIMARY KEY (`FeedModerationLogId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `FeedPost` (
    `FeedPostId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AuthorId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Text` varchar(4000) CHARACTER SET utf8mb4 NOT NULL,
    `Audience` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `CountryCode` varchar(8) CHARACTER SET utf8mb4 NULL,
    `SubdivisionCode` varchar(12) CHARACTER SET utf8mb4 NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NULL,
    `ReactionCount` int NOT NULL,
    `CommentCount` int NOT NULL,
    `ReportCount` int NOT NULL,
    `HiddenAt` datetime(6) NULL,
    `ModerationReason` varchar(24) CHARACTER SET utf8mb4 NULL,
    `ReviewedAt` datetime(6) NULL,
    `ReviewedById` char(36) COLLATE ascii_general_ci NULL,
    `HiddenReason` varchar(300) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    `DeletedAt` datetime(6) NULL,
    CONSTRAINT `PK_FeedPost` PRIMARY KEY (`FeedPostId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `FeedPostImage` (
    `FeedPostImageId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedPostId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Position` int NOT NULL,
    `ContentType` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
    `SizeBytes` int NOT NULL,
    `Data` longblob NOT NULL,
    `StorageKey` varchar(200) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_FeedPostImage` PRIMARY KEY (`FeedPostImageId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `FeedPostTag` (
    `FeedPostTagId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedPostId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Tag` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `Display` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_FeedPostTag` PRIMARY KEY (`FeedPostTagId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `FeedReaction` (
    `FeedReactionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedPostId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Kind` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_FeedReaction` PRIMARY KEY (`FeedReactionId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `FeedReport` (
    `FeedReportId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedPostId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ReporterId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Reason` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Details` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Status` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `ResolvedById` char(36) COLLATE ascii_general_ci NULL,
    `ResolvedAt` datetime(6) NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_FeedReport` PRIMARY KEY (`FeedReportId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `FeedSavedPost` (
    `FeedSavedPostId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FeedPostId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_FeedSavedPost` PRIMARY KEY (`FeedSavedPostId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `HealthProblem` (
    `HealthProblemId` char(36) COLLATE ascii_general_ci NOT NULL,
    `OrganizationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedById` char(36) COLLATE ascii_general_ci NOT NULL,
    `Specialty` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `Kind` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Region` varchar(30) CHARACTER SET utf8mb4 NULL,
    `Side` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Tissue` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Mechanism` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Diagnosis` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `Onset` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Context` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `AdaptiveEquipment` tinyint(1) NOT NULL,
    `StartDate` datetime(6) NOT NULL,
    `ExpectedReturn` datetime(6) NULL,
    `Availability` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `Restriction` varchar(300) CHARACTER SET utf8mb4 NULL,
    `UnavailableSince` datetime(6) NULL,
    `TimeLossDays` int NOT NULL,
    `Status` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `ClosedAt` datetime(6) NULL,
    `ClosedById` char(36) COLLATE ascii_general_ci NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_HealthProblem` PRIMARY KEY (`HealthProblemId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `LevelEvent` (
    `LevelEventId` char(36) COLLATE ascii_general_ci NOT NULL,
    `NameLevel` longtext CHARACTER SET utf8mb4 NULL,
    `Description` longtext CHARACTER SET utf8mb4 NULL,
    `Status` tinyint(1) NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_LevelEvent` PRIMARY KEY (`LevelEventId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `MacrocycleChangeRequest` (
    `MacrocycleChangeRequestId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MacrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `RequesterId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TargetKind` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `TargetId` char(36) COLLATE ascii_general_ci NULL,
    `TargetLabel` varchar(120) CHARACTER SET utf8mb4 NOT NULL,
    `Field` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `CurrentValue` varchar(200) CHARACTER SET utf8mb4 NULL,
    `ProposedValue` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `ProposedLoad` double NULL,
    `ProposedMicroTypeId` char(36) COLLATE ascii_general_ci NULL,
    `PayloadJson` longtext CHARACTER SET utf8mb4 NULL,
    `Reason` varchar(1000) CHARACTER SET utf8mb4 NOT NULL,
    `Status` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `DecidedById` char(36) COLLATE ascii_general_ci NULL,
    `DecidedAt` datetime(6) NULL,
    `DecisionNote` varchar(500) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_MacrocycleChangeRequest` PRIMARY KEY (`MacrocycleChangeRequestId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `MacrocycleComment` (
    `MacrocycleCommentId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MacrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ChangeRequestId` char(36) COLLATE ascii_general_ci NULL,
    `AuthorId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Text` varchar(2000) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_MacrocycleComment` PRIMARY KEY (`MacrocycleCommentId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `ManualPayment` (
    `ManualPaymentId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `SubscriptionTypeId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Period` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Method` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `AmountInCents` bigint NOT NULL,
    `Currency` varchar(3) CHARACTER SET utf8mb4 NOT NULL,
    `ExchangeRate` decimal(18,6) NULL,
    `PaidAt` datetime(6) NOT NULL,
    `Reference` varchar(80) CHARACTER SET utf8mb4 NULL,
    `UserNote` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Status` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `SubmittedAt` datetime(6) NOT NULL,
    `ReviewedAt` datetime(6) NULL,
    `ReviewerId` char(36) COLLATE ascii_general_ci NULL,
    `RejectReason` varchar(500) CHARACTER SET utf8mb4 NULL,
    `AdminNote` varchar(500) CHARACTER SET utf8mb4 NULL,
    `ReceivedAmountInCents` bigint NULL,
    `ReceivedCurrency` varchar(3) CHARACTER SET utf8mb4 NULL,
    `PaymentId` char(36) COLLATE ascii_general_ci NULL,
    `SubscriptionId` char(36) COLLATE ascii_general_ci NULL,
    `ActivatedUntil` datetime(6) NULL,
    CONSTRAINT `PK_ManualPayment` PRIMARY KEY (`ManualPaymentId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `ManualPaymentReceipt` (
    `ManualPaymentId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ContentType` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `SizeBytes` int NOT NULL,
    `Data` longtext CHARACTER SET utf8mb4 NOT NULL,
    `StorageKey` varchar(200) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_ManualPaymentReceipt` PRIMARY KEY (`ManualPaymentId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `MicrocycleDayMark` (
    `MicrocycleDayMarkId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MicrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `DayOfWeek` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `Kind` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Note` varchar(200) CHARACTER SET utf8mb4 NULL,
    `CreatedById` char(36) COLLATE ascii_general_ci NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_MicrocycleDayMark` PRIMARY KEY (`MicrocycleDayMarkId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `MicrocycleType` (
    `MicrocycleTypeId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
    `ShortCode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Description` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Status` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_MicrocycleType` PRIMARY KEY (`MicrocycleTypeId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `ModuleError` (
    `ModuleErrorId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` longtext CHARACTER SET utf8mb4 NOT NULL,
    `Description` longtext CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_ModuleError` PRIMARY KEY (`ModuleErrorId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `NotificationType` (
    `NotificationTypeId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` longtext CHARACTER SET utf8mb4 NULL,
    `Description` longtext CHARACTER SET utf8mb4 NULL,
    `Status` tinyint(1) NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_NotificationType` PRIMARY KEY (`NotificationTypeId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `Organization` (
    `OrganizationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` varchar(120) CHARACTER SET utf8mb4 NOT NULL,
    `Kind` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Country` varchar(60) CHARACTER SET utf8mb4 NULL,
    `SubscriptionTypeId` char(36) COLLATE ascii_general_ci NULL,
    `CoachSeats` int NOT NULL,
    `AthleteSeats` int NOT NULL,
    `BiomedSeats` int NOT NULL,
    `EndsAt` datetime(6) NULL,
    `Status` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `Notes` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `ShortName` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Description` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Logo` longtext CHARACTER SET utf8mb4 NULL,
    `Website` varchar(300) CHARACTER SET utf8mb4 NULL,
    `Social` varchar(200) CHARACTER SET utf8mb4 NULL,
    `CountryCode` varchar(2) CHARACTER SET utf8mb4 NULL,
    `SubdivisionCode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `SubdivisionName` varchar(80) CHARACTER SET utf8mb4 NULL,
    `MunicipalityCode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `MunicipalityName` varchar(80) CHARACTER SET utf8mb4 NULL,
    `City` varchar(80) CHARACTER SET utf8mb4 NULL,
    `PostalCode` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Address` varchar(200) CHARACTER SET utf8mb4 NULL,
    `ContactEmail` varchar(200) CHARACTER SET utf8mb4 NULL,
    `Phone` varchar(30) CHARACTER SET utf8mb4 NULL,
    `LegalName` varchar(200) CHARACTER SET utf8mb4 NULL,
    `TaxIdType` varchar(40) CHARACTER SET utf8mb4 NULL,
    `TaxId` varchar(40) CHARACTER SET utf8mb4 NULL,
    `RegistryNumber` varchar(80) CHARACTER SET utf8mb4 NULL,
    `RegistryIssuer` varchar(120) CHARACTER SET utf8mb4 NULL,
    `FoundedOn` datetime(6) NULL,
    `RepName` varchar(120) CHARACTER SET utf8mb4 NULL,
    `RepTitle` varchar(80) CHARACTER SET utf8mb4 NULL,
    `RepDocType` varchar(40) CHARACTER SET utf8mb4 NULL,
    `RepDocNumber` varchar(40) CHARACTER SET utf8mb4 NULL,
    `AffiliationsJson` longtext CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_Organization` PRIMARY KEY (`OrganizationId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `OrganizationMember` (
    `OrganizationMemberId` char(36) COLLATE ascii_general_ci NOT NULL,
    `OrganizationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NULL,
    `Email` varchar(200) CHARACTER SET utf8mb4 NULL,
    `Role` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Specialty` varchar(12) CHARACTER SET utf8mb4 NULL,
    `TeamScopeJson` longtext CHARACTER SET utf8mb4 NULL,
    `Status` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NULL,
    `InvitedById` char(36) COLLATE ascii_general_ci NULL,
    `InvitedAt` datetime(6) NOT NULL,
    `JoinedAt` datetime(6) NULL,
    `EndedAt` datetime(6) NULL,
    CONSTRAINT `PK_OrganizationMember` PRIMARY KEY (`OrganizationMemberId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `OrganizationPayment` (
    `OrganizationPaymentId` char(36) COLLATE ascii_general_ci NOT NULL,
    `OrganizationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AmountInCents` bigint NOT NULL,
    `Currency` varchar(8) CHARACTER SET utf8mb4 NOT NULL,
    `Method` varchar(60) CHARACTER SET utf8mb4 NULL,
    `Reference` varchar(120) CHARACTER SET utf8mb4 NULL,
    `Notes` varchar(500) CHARACTER SET utf8mb4 NULL,
    `PaidAt` datetime(6) NOT NULL,
    `PreviousEndsAt` datetime(6) NULL,
    `NewEndsAt` datetime(6) NULL,
    `RecordedById` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_OrganizationPayment` PRIMARY KEY (`OrganizationPaymentId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `PaymentMethodSetting` (
    `Key` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Name` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `Details` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Link` varchar(300) CHARACTER SET utf8mb4 NULL,
    `Currency` varchar(3) CHARACTER SET utf8mb4 NOT NULL,
    `Enabled` tinyint(1) NOT NULL,
    `SortOrder` int NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_PaymentMethodSetting` PRIMARY KEY (`Key`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `PlanningTypeName` (
    `PlanningTypeNameId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Kind` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `TypeKey` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Name` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `Description` varchar(300) CHARACTER SET utf8mb4 NULL,
    `UpdatedById` char(36) COLLATE ascii_general_ci NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_PlanningTypeName` PRIMARY KEY (`PlanningTypeNameId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `ProfileVerification` (
    `ProfileVerificationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Role` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `Status` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `FullName` varchar(120) CHARACTER SET utf8mb4 NOT NULL,
    `BirthDate` datetime(6) NULL,
    `DocumentType` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `DocumentLast4` varchar(8) CHARACTER SET utf8mb4 NOT NULL,
    `Category` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Club` varchar(120) CHARACTER SET utf8mb4 NULL,
    `ProofKind` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `EndorserCoachId` char(36) COLLATE ascii_general_ci NULL,
    `EndorsementStatus` varchar(10) CHARACTER SET utf8mb4 NULL,
    `EndorsedAt` datetime(6) NULL,
    `ConsentAt` datetime(6) NOT NULL,
    `SubmittedAt` datetime(6) NOT NULL,
    `ReviewedAt` datetime(6) NULL,
    `ReviewerId` char(36) COLLATE ascii_general_ci NULL,
    `ReviewNote` varchar(500) CHARACTER SET utf8mb4 NULL,
    `ChecksJson` longtext CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_ProfileVerification` PRIMARY KEY (`ProfileVerificationId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `ProfileVerificationFile` (
    `ProfileVerificationFileId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ProfileVerificationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Kind` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `ContentType` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `SizeBytes` int NOT NULL,
    `Data` longtext CHARACTER SET utf8mb4 NOT NULL,
    `StorageKey` varchar(200) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_ProfileVerificationFile` PRIMARY KEY (`ProfileVerificationFileId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `Quiz` (
    `QuizId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NULL,
    `Title` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Description` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `PassPercent` int NOT NULL,
    `ShuffleQuestions` tinyint(1) NOT NULL,
    `ShuffleOptions` tinyint(1) NOT NULL,
    `IsArchived` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_Quiz` PRIMARY KEY (`QuizId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `QuizAttempt` (
    `QuizAttemptId` char(36) COLLATE ascii_general_ci NOT NULL,
    `QuizId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `SessionPartId` char(36) COLLATE ascii_general_ci NULL,
    `StartedAt` datetime(6) NOT NULL,
    `SubmittedAt` datetime(6) NULL,
    `Score` double NOT NULL,
    `MaxScore` double NOT NULL,
    `Percent` double NOT NULL,
    `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `AnswersJson` text CHARACTER SET utf8mb4 NOT NULL,
    `GradedById` char(36) COLLATE ascii_general_ci NULL,
    `GradedAt` datetime(6) NULL,
    CONSTRAINT `PK_QuizAttempt` PRIMARY KEY (`QuizAttemptId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `RankingClaim` (
    `RankingClaimId` char(36) COLLATE ascii_general_ci NOT NULL,
    `RankingEntryId` char(36) COLLATE ascii_general_ci NOT NULL,
    `RankingPublicationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Status` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `ResolvedAt` datetime(6) NULL,
    CONSTRAINT `PK_RankingClaim` PRIMARY KEY (`RankingClaimId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `RankingEntry` (
    `RankingEntryId` char(36) COLLATE ascii_general_ci NOT NULL,
    `RankingPublicationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Position` int NOT NULL,
    `Name` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `CountryCode` varchar(2) CHARACTER SET utf8mb4 NULL,
    `CountryText` varchar(80) CHARACTER SET utf8mb4 NULL,
    `Region` varchar(120) CHARACTER SET utf8mb4 NULL,
    `Points` decimal(10,2) NULL,
    `LinkedUserId` char(36) COLLATE ascii_general_ci NULL,
    `LinkDismissed` tinyint(1) NOT NULL,
    `SortOrder` int NOT NULL,
    CONSTRAINT `PK_RankingEntry` PRIMARY KEY (`RankingEntryId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `RankingPublication` (
    `RankingPublicationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Scope` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `CountryCode` varchar(2) CHARACTER SET utf8mb4 NOT NULL,
    `Event` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Branch` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `RankingDate` datetime(6) NOT NULL,
    `Source` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `SourceUrl` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Status` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `PublishedAt` datetime(6) NULL,
    `CreatedById` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_RankingPublication` PRIMARY KEY (`RankingPublicationId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `ReminderLog` (
    `ReminderLogId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Kind` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `RefKey` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_ReminderLog` PRIMARY KEY (`ReminderLogId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `ReportTemplate` (
    `ReportTemplateId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` varchar(120) CHARACTER SET utf8mb4 NOT NULL,
    `Description` varchar(300) CHARACTER SET utf8mb4 NULL,
    `IsDefault` tinyint(1) NOT NULL,
    `ComponentsJson` text CHARACTER SET utf8mb4 NOT NULL,
    `UpdatedById` char(36) COLLATE ascii_general_ci NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_ReportTemplate` PRIMARY KEY (`ReportTemplateId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `Rol` (
    `RolId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Description` longtext CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_Rol` PRIMARY KEY (`RolId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `RuleQuestion` (
    `RuleQuestionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `OwnerId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Type` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Topic` varchar(80) CHARACTER SET utf8mb4 NOT NULL,
    `Difficulty` int NOT NULL,
    `RuleRef` varchar(40) CHARACTER SET utf8mb4 NULL,
    `Text` text CHARACTER SET utf8mb4 NOT NULL,
    `OptionsJson` text CHARACTER SET utf8mb4 NOT NULL,
    `Explanation` text CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_RuleQuestion` PRIMARY KEY (`RuleQuestionId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `SaremasTemplate` (
    `SaremasTemplateId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` varchar(120) CHARACTER SET utf8mb4 NOT NULL,
    `Description` varchar(500) CHARACTER SET utf8mb4 NULL,
    `PlanJson` text CHARACTER SET utf8mb4 NOT NULL,
    `IsArchived` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_SaremasTemplate` PRIMARY KEY (`SaremasTemplateId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `SubscriptionType` (
    `SubscriptionTypeId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `Description` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Audience` varchar(16) CHARACTER SET utf8mb4 NULL,
    `PriceInCents` int NOT NULL,
    `AnnualPriceInCents` int NULL,
    `StripeProductId` longtext CHARACTER SET utf8mb4 NULL,
    `StripeMonthlyPriceId` longtext CHARACTER SET utf8mb4 NULL,
    `StripeAnnualPriceId` longtext CHARACTER SET utf8mb4 NULL,
    `Features` longtext CHARACTER SET utf8mb4 NULL,
    `TeamLimit` int NULL,
    `AthleteLimit` int NULL,
    `MonthlyEvaluationLimit` int NULL,
    `HasAdvancedStatistics` tinyint(1) NOT NULL,
    `HasPremiumChat` tinyint(1) NOT NULL,
    `IsActive` tinyint(1) NOT NULL,
    `IsDefault` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_SubscriptionType` PRIMARY KEY (`SubscriptionTypeId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `TeamEmailInvitation` (
    `TeamEmailInvitationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Email` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Name` varchar(100) CHARACTER SET utf8mb4 NULL,
    `Message` varchar(300) CHARACTER SET utf8mb4 NULL,
    `Token` varchar(64) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `ExpiresAt` datetime(6) NOT NULL,
    `LastSentAt` datetime(6) NOT NULL,
    `SentCount` int NOT NULL,
    `ClaimedAt` datetime(6) NULL,
    `ClaimedUserId` char(36) COLLATE ascii_general_ci NULL,
    `CancelledAt` datetime(6) NULL,
    `Role` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_TeamEmailInvitation` PRIMARY KEY (`TeamEmailInvitationId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `TeamMacrocycle` (
    `TeamMacrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `StartDate` datetime(6) NOT NULL,
    `EndDate` datetime(6) NOT NULL,
    `Notes` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `PlanningModel` varchar(20) CHARACTER SET utf8mb4 NULL,
    `AthleteIdsJson` text CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    `GeneratedAt` datetime(6) NULL,
    CONSTRAINT `PK_TeamMacrocycle` PRIMARY KEY (`TeamMacrocycleId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `TeamTrainingSettings` (
    `TeamId` char(36) COLLATE ascii_general_ci NOT NULL,
    `RequireLocation` tinyint(1) NOT NULL,
    `VenueName` varchar(150) CHARACTER SET utf8mb4 NULL,
    `VenueLatitude` double NULL,
    `VenueLongitude` double NULL,
    `VenueRadiusMeters` int NOT NULL,
    `RequirePhotos` tinyint(1) NOT NULL,
    `MinPhotos` int NOT NULL,
    `EnforcePace` tinyint(1) NOT NULL,
    `ThrowsPerSet` int NULL,
    `UpdatedById` char(36) COLLATE ascii_general_ci NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_TeamTrainingSettings` PRIMARY KEY (`TeamId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `TechnicalNameOverride` (
    `TechnicalNameOverrideId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ComponentKey` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Code` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Name` varchar(80) CHARACTER SET utf8mb4 NOT NULL,
    `UpdatedById` char(36) COLLATE ascii_general_ci NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_TechnicalNameOverride` PRIMARY KEY (`TechnicalNameOverrideId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `TicketAttachment` (
    `AttachmentId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TicketId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TicketMessageId` char(36) COLLATE ascii_general_ci NULL,
    `FileName` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `ContentType` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `SizeBytes` bigint NOT NULL,
    `DataBase64` longtext CHARACTER SET utf8mb4 NOT NULL,
    `StorageKey` varchar(200) CHARACTER SET utf8mb4 NULL,
    `UploadedById` char(36) COLLATE ascii_general_ci NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_TicketAttachment` PRIMARY KEY (`AttachmentId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `User` (
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Dni` longtext CHARACTER SET utf8mb4 NULL,
    `FirstName` longtext CHARACTER SET utf8mb4 NULL,
    `LastName` longtext CHARACTER SET utf8mb4 NULL,
    `Email` longtext CHARACTER SET utf8mb4 NULL,
    `Password` longtext CHARACTER SET utf8mb4 NULL,
    `Address` longtext CHARACTER SET utf8mb4 NULL,
    `Country` longtext CHARACTER SET utf8mb4 NULL,
    `CountryCode` varchar(2) CHARACTER SET utf8mb4 NULL,
    `SubdivisionCode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `MunicipalityCode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `City` varchar(100) CHARACTER SET utf8mb4 NULL,
    `Image` longtext CHARACTER SET utf8mb4 NULL,
    `Category` longtext CHARACTER SET utf8mb4 NULL,
    `Seniority` datetime(6) NULL,
    `BirthDate` datetime(6) NULL,
    `Gender` varchar(10) CHARACTER SET utf8mb4 NULL,
    `DocumentType` varchar(5) CHARACTER SET utf8mb4 NULL,
    `Phone` varchar(30) CHARACTER SET utf8mb4 NULL,
    `EmergencyContactName` varchar(100) CHARACTER SET utf8mb4 NULL,
    `EmergencyContactPhone` varchar(30) CHARACTER SET utf8mb4 NULL,
    `DominantHand` varchar(10) CHARACTER SET utf8mb4 NULL,
    `HeightCm` double NULL,
    `WeightKg` double NULL,
    `ShirtSize` varchar(10) CHARACTER SET utf8mb4 NULL,
    `JacketSize` varchar(10) CHARACTER SET utf8mb4 NULL,
    `PantsSize` varchar(10) CHARACTER SET utf8mb4 NULL,
    `ShoeSize` varchar(6) CHARACTER SET utf8mb4 NULL,
    `SizeNotes` varchar(300) CHARACTER SET utf8mb4 NULL,
    `SportAssistant` varchar(100) CHARACTER SET utf8mb4 NULL,
    `Club` varchar(120) CHARACTER SET utf8mb4 NULL,
    `Status` tinyint(1) NULL,
    `LastLoginAt` datetime(6) NULL,
    `MustChangePassword` tinyint(1) NOT NULL,
    `TimeZone` varchar(60) CHARACTER SET utf8mb4 NULL,
    `Language` varchar(5) CHARACTER SET utf8mb4 NULL,
    `DisabledAt` datetime(6) NULL,
    `DisabledReason` varchar(250) CHARACTER SET utf8mb4 NULL,
    `DeletedAt` datetime(6) NULL,
    `FailedLoginCount` int NOT NULL,
    `LockoutUntil` datetime(6) NULL,
    `TermsAcceptedAt` datetime(6) NULL,
    `VerifiedAt` datetime(6) NULL,
    `VerifiedRole` varchar(12) CHARACTER SET utf8mb4 NULL,
    `VerifiedSummary` varchar(200) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_User` PRIMARY KEY (`UserId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `UserBlock` (
    `UserBlockId` char(36) COLLATE ascii_general_ci NOT NULL,
    `BlockerId` char(36) COLLATE ascii_general_ci NOT NULL,
    `BlockedId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_UserBlock` PRIMARY KEY (`UserBlockId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `UserFollow` (
    `UserFollowId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FollowerId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FollowedId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_UserFollow` PRIMARY KEY (`UserFollowId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `UserPushToken` (
    `UserPushTokenId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Token` varchar(512) CHARACTER SET utf8mb4 NOT NULL,
    `Platform` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `LastSeenAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_UserPushToken` PRIMARY KEY (`UserPushTokenId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `UserReminderSetting` (
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `SessionReminders` tinyint(1) NOT NULL,
    `WellnessReminders` tinyint(1) NOT NULL,
    `WellnessHour` int NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_UserReminderSetting` PRIMARY KEY (`UserId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `UserSignature` (
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ContentType` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `ImageBase64` longtext CHARACTER SET utf8mb4 NOT NULL,
    `StorageKey` varchar(200) CHARACTER SET utf8mb4 NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_UserSignature` PRIMARY KEY (`UserId`)
) CHARACTER SET=utf8mb4;


CREATE TABLE `BocciaBallCalibration` (
    `BocciaBallCalibrationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `BocciaBallId` char(36) COLLATE ascii_general_ci NOT NULL,
    `RampHeightCm` double NOT NULL,
    `DistanceCm` double NOT NULL,
    `MeasuredAt` datetime(6) NOT NULL,
    `Floor` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `IsOut` tinyint(1) NOT NULL,
    CONSTRAINT `PK_BocciaBallCalibration` PRIMARY KEY (`BocciaBallCalibrationId`),
    CONSTRAINT `FK_BocciaBallCalibration_BocciaBall_BocciaBallId` FOREIGN KEY (`BocciaBallId`) REFERENCES `BocciaBall` (`BocciaBallId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `LogError` (
    `LogErrorId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ModuleErrorId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Location` longtext CHARACTER SET utf8mb4 NOT NULL,
    `ErrorMessage` longtext CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_LogError` PRIMARY KEY (`LogErrorId`),
    CONSTRAINT `FK_LogError_ModuleError_ModuleErrorId` FOREIGN KEY (`ModuleErrorId`) REFERENCES `ModuleError` (`ModuleErrorId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `QuizItem` (
    `QuizItemId` char(36) COLLATE ascii_general_ci NOT NULL,
    `QuizId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Order` int NOT NULL,
    `Points` double NOT NULL,
    `SourceId` varchar(60) CHARACTER SET utf8mb4 NULL,
    `Type` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Topic` varchar(80) CHARACTER SET utf8mb4 NULL,
    `RuleRef` varchar(40) CHARACTER SET utf8mb4 NULL,
    `Text` text CHARACTER SET utf8mb4 NOT NULL,
    `OptionsJson` text CHARACTER SET utf8mb4 NOT NULL,
    `Explanation` text CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_QuizItem` PRIMARY KEY (`QuizItemId`),
    CONSTRAINT `FK_QuizItem_Quiz_QuizId` FOREIGN KEY (`QuizId`) REFERENCES `Quiz` (`QuizId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `TeamMacrocycleEvent` (
    `TeamMacrocycleEventId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TeamMacrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Type` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Level` varchar(20) CHARACTER SET utf8mb4 NULL,
    `StartDate` datetime(6) NOT NULL,
    `EndDate` datetime(6) NOT NULL,
    `Location` varchar(200) CHARACTER SET utf8mb4 NULL,
    `PlaceCode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Notes` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `AthleteIdsJson` text CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_TeamMacrocycleEvent` PRIMARY KEY (`TeamMacrocycleEventId`),
    CONSTRAINT `FK_TeamMacrocycleEvent_TeamMacrocycle_TeamMacrocycleId` FOREIGN KEY (`TeamMacrocycleId`) REFERENCES `TeamMacrocycle` (`TeamMacrocycleId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `TeamMacrocycleLink` (
    `TeamMacrocycleLinkId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TeamMacrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MacrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `SyncedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_TeamMacrocycleLink` PRIMARY KEY (`TeamMacrocycleLinkId`),
    CONSTRAINT `FK_TeamMacrocycleLink_TeamMacrocycle_TeamMacrocycleId` FOREIGN KEY (`TeamMacrocycleId`) REFERENCES `TeamMacrocycle` (`TeamMacrocycleId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `CoachMicrocycleTypeDistribution` (
    `CoachMicrocycleTypeDistributionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MicrocycleTypeId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FisicaGeneral` double NOT NULL,
    `FisicaEspecial` double NOT NULL,
    `Tecnica` double NOT NULL,
    `Tactica` double NOT NULL,
    `Teorica` double NOT NULL,
    `Psicologica` double NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_CoachMicrocycleTypeDistribution` PRIMARY KEY (`CoachMicrocycleTypeDistributionId`),
    CONSTRAINT `FK_CoachMicrocycleTypeDistribution_MicrocycleType_MicrocycleTyp~` FOREIGN KEY (`MicrocycleTypeId`) REFERENCES `MicrocycleType` (`MicrocycleTypeId`) ON DELETE CASCADE,
    CONSTRAINT `FK_CoachMicrocycleTypeDistribution_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `Event` (
    `EventId` char(36) COLLATE ascii_general_ci NOT NULL,
    `NameEvent` longtext CHARACTER SET utf8mb4 NULL,
    `DescriptionEvent` longtext CHARACTER SET utf8mb4 NULL,
    `Location` longtext CHARACTER SET utf8mb4 NULL,
    `Country` longtext CHARACTER SET utf8mb4 NULL,
    `EndDate` datetime(6) NOT NULL,
    `StartDate` datetime(6) NOT NULL,
    `Status` tinyint(1) NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `LevelEventId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_Event` PRIMARY KEY (`EventId`),
    CONSTRAINT `FK_Event_LevelEvent_LevelEventId` FOREIGN KEY (`LevelEventId`) REFERENCES `LevelEvent` (`LevelEventId`) ON DELETE CASCADE,
    CONSTRAINT `FK_Event_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `MicrocycleTypeDayDefault` (
    `MicrocycleTypeDayDefaultId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MicrocycleTypeId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NULL,
    `DayOfWeek` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `ThrowPercentage` double NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_MicrocycleTypeDayDefault` PRIMARY KEY (`MicrocycleTypeDayDefaultId`),
    CONSTRAINT `FK_MicrocycleTypeDayDefault_MicrocycleType_MicrocycleTypeId` FOREIGN KEY (`MicrocycleTypeId`) REFERENCES `MicrocycleType` (`MicrocycleTypeId`) ON DELETE CASCADE,
    CONSTRAINT `FK_MicrocycleTypeDayDefault_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE SET NULL
) CHARACTER SET=utf8mb4;


CREATE TABLE `NotificationMessage` (
    `NotificationMessageId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Message` longtext CHARACTER SET utf8mb4 NULL,
    `Status` tinyint(1) NULL,
    `Image` longtext CHARACTER SET utf8mb4 NULL,
    `SenderId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ReceiverId` char(36) COLLATE ascii_general_ci NOT NULL,
    `NotificationTypeId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ReferenceId` char(36) COLLATE ascii_general_ci NULL,
    `Title` varchar(150) CHARACTER SET utf8mb4 NULL,
    `Kind` varchar(30) CHARACTER SET utf8mb4 NULL,
    `Target` varchar(200) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NULL,
    `ReadAt` datetime(6) NULL,
    `HiddenAt` datetime(6) NULL,
    CONSTRAINT `PK_NotificationMessage` PRIMARY KEY (`NotificationMessageId`),
    CONSTRAINT `FK_NotificationMessage_NotificationType_NotificationTypeId` FOREIGN KEY (`NotificationTypeId`) REFERENCES `NotificationType` (`NotificationTypeId`) ON DELETE CASCADE,
    CONSTRAINT `FK_NotificationMessage_User_ReceiverId` FOREIGN KEY (`ReceiverId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE,
    CONSTRAINT `FK_NotificationMessage_User_SenderId` FOREIGN KEY (`SenderId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `Pqrs` (
    `PqrsId` char(36) COLLATE ascii_general_ci NOT NULL,
    `FilingNumber` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Type` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Subject` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `Description` varchar(4000) CHARACTER SET utf8mb4 NOT NULL,
    `RequesterId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AssignedToId` char(36) COLLATE ascii_general_ci NULL,
    `DueDate` datetime(6) NOT NULL,
    `Response` varchar(4000) CHARACTER SET utf8mb4 NULL,
    `RespondedById` char(36) COLLATE ascii_general_ci NULL,
    `RespondedAt` datetime(6) NULL,
    `ClosedAt` datetime(6) NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_Pqrs` PRIMARY KEY (`PqrsId`),
    CONSTRAINT `FK_Pqrs_User_AssignedToId` FOREIGN KEY (`AssignedToId`) REFERENCES `User` (`UserId`) ON DELETE SET NULL,
    CONSTRAINT `FK_Pqrs_User_RequesterId` FOREIGN KEY (`RequesterId`) REFERENCES `User` (`UserId`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;


CREATE TABLE `RefreshToken` (
    `RefreshTokenId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TokenHash` varchar(64) CHARACTER SET utf8mb4 NOT NULL,
    `FamilyId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `ExpiresAt` datetime(6) NOT NULL,
    `RevokedAt` datetime(6) NULL,
    `RevokedReason` varchar(32) CHARACTER SET utf8mb4 NULL,
    `ReplacedByTokenId` char(36) COLLATE ascii_general_ci NULL,
    `CreatedByIp` varchar(45) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_RefreshToken` PRIMARY KEY (`RefreshTokenId`),
    CONSTRAINT `FK_RefreshToken_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `Session` (
    `SessionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    CONSTRAINT `PK_Session` PRIMARY KEY (`SessionId`),
    CONSTRAINT `FK_Session_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `Subscription` (
    `SubscriptionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `SubscriptionTypeId` char(36) COLLATE ascii_general_ci NOT NULL,
    `StripeSubscriptionId` longtext CHARACTER SET utf8mb4 NULL,
    `StripeCustomerId` longtext CHARACTER SET utf8mb4 NULL,
    `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `StartDate` datetime(6) NOT NULL,
    `EndDate` datetime(6) NULL,
    `NextRenewalDate` datetime(6) NULL,
    `CanceledAt` datetime(6) NULL,
    `IsTrial` tinyint(1) NOT NULL,
    `TrialEndDate` datetime(6) NULL,
    `IsAnnual` tinyint(1) NOT NULL,
    `PricePaidInCents` int NULL,
    `Currency` varchar(3) CHARACTER SET utf8mb4 NOT NULL,
    `Notes` longtext CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_Subscription` PRIMARY KEY (`SubscriptionId`),
    CONSTRAINT `FK_Subscription_SubscriptionType_SubscriptionTypeId` FOREIGN KEY (`SubscriptionTypeId`) REFERENCES `SubscriptionType` (`SubscriptionTypeId`) ON DELETE CASCADE,
    CONSTRAINT `FK_Subscription_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `SupportTicket` (
    `TicketId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TicketNumber` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Subject` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `Description` varchar(4000) CHARACTER SET utf8mb4 NOT NULL,
    `Category` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Priority` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `RequesterId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AssignedToId` char(36) COLLATE ascii_general_ci NULL,
    `DueAt` datetime(6) NOT NULL,
    `FirstResponseAt` datetime(6) NULL,
    `ResolvedAt` datetime(6) NULL,
    `ClosedAt` datetime(6) NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_SupportTicket` PRIMARY KEY (`TicketId`),
    CONSTRAINT `FK_SupportTicket_User_AssignedToId` FOREIGN KEY (`AssignedToId`) REFERENCES `User` (`UserId`) ON DELETE SET NULL,
    CONSTRAINT `FK_SupportTicket_User_RequesterId` FOREIGN KEY (`RequesterId`) REFERENCES `User` (`UserId`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;


CREATE TABLE `Team` (
    `TeamId` char(36) COLLATE ascii_general_ci NOT NULL,
    `NameTeam` longtext CHARACTER SET utf8mb4 NULL,
    `Description` longtext CHARACTER SET utf8mb4 NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Status` tinyint(1) NULL,
    `Image` longtext CHARACTER SET utf8mb4 NULL,
    `Bc1` tinyint(1) NULL,
    `Bc2` tinyint(1) NULL,
    `Bc3` tinyint(1) NULL,
    `Bc4` tinyint(1) NULL,
    `Pairs` tinyint(1) NULL,
    `Teams` tinyint(1) NULL,
    `Country` longtext CHARACTER SET utf8mb4 NULL,
    `Region` longtext CHARACTER SET utf8mb4 NULL,
    `Level` varchar(12) CHARACTER SET utf8mb4 NULL,
    `CountryCode` varchar(2) CHARACTER SET utf8mb4 NULL,
    `SubdivisionCode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `MunicipalityCode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `City` varchar(100) CHARACTER SET utf8mb4 NULL,
    `OrganizationId` char(36) COLLATE ascii_general_ci NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_Team` PRIMARY KEY (`TeamId`),
    CONSTRAINT `FK_Team_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `UserRol` (
    `Id` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `RolId` char(36) COLLATE ascii_general_ci NOT NULL,
    `DateCreation` datetime(6) NOT NULL,
    CONSTRAINT `PK_UserRol` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_UserRol_Rol_RolId` FOREIGN KEY (`RolId`) REFERENCES `Rol` (`RolId`) ON DELETE CASCADE,
    CONSTRAINT `FK_UserRol_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `Achievement` (
    `AchievementId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Status` tinyint(1) NULL,
    `Ranked` int NOT NULL,
    `EventId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_Achievement` PRIMARY KEY (`AchievementId`),
    CONSTRAINT `FK_Achievement_Event_EventId` FOREIGN KEY (`EventId`) REFERENCES `Event` (`EventId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `PqrsEvent` (
    `PqrsEventId` char(36) COLLATE ascii_general_ci NOT NULL,
    `PqrsId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Type` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `FromStatus` varchar(20) CHARACTER SET utf8mb4 NULL,
    `ToStatus` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Message` varchar(4000) CHARACTER SET utf8mb4 NULL,
    `IsInternal` tinyint(1) NOT NULL,
    `AuthorId` char(36) COLLATE ascii_general_ci NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_PqrsEvent` PRIMARY KEY (`PqrsEventId`),
    CONSTRAINT `FK_PqrsEvent_Pqrs_PqrsId` FOREIGN KEY (`PqrsId`) REFERENCES `Pqrs` (`PqrsId`) ON DELETE CASCADE,
    CONSTRAINT `FK_PqrsEvent_User_AuthorId` FOREIGN KEY (`AuthorId`) REFERENCES `User` (`UserId`) ON DELETE SET NULL
) CHARACTER SET=utf8mb4;


CREATE TABLE `Payment` (
    `PaymentId` char(36) COLLATE ascii_general_ci NOT NULL,
    `SubscriptionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `StripePaymentIntentId` longtext CHARACTER SET utf8mb4 NULL,
    `StripeInvoiceId` longtext CHARACTER SET utf8mb4 NULL,
    `AmountInCents` int NOT NULL,
    `Currency` varchar(3) CHARACTER SET utf8mb4 NOT NULL,
    `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `PaymentMethod` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Description` varchar(500) CHARACTER SET utf8mb4 NULL,
    `PaymentDate` datetime(6) NOT NULL,
    `ProcessedAt` datetime(6) NULL,
    `RefundedAt` datetime(6) NULL,
    `RefundedAmountInCents` int NULL,
    `FailureReason` longtext CHARACTER SET utf8mb4 NULL,
    `FailureCode` longtext CHARACTER SET utf8mb4 NULL,
    `Metadata` longtext CHARACTER SET utf8mb4 NULL,
    `ReceiptNumber` longtext CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_Payment` PRIMARY KEY (`PaymentId`),
    CONSTRAINT `FK_Payment_Subscription_SubscriptionId` FOREIGN KEY (`SubscriptionId`) REFERENCES `Subscription` (`SubscriptionId`) ON DELETE CASCADE,
    CONSTRAINT `FK_Payment_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `TicketMessage` (
    `TicketMessageId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TicketId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AuthorId` char(36) COLLATE ascii_general_ci NULL,
    `Body` varchar(4000) CHARACTER SET utf8mb4 NOT NULL,
    `IsInternal` tinyint(1) NOT NULL,
    `IsSystem` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `PK_TicketMessage` PRIMARY KEY (`TicketMessageId`),
    CONSTRAINT `FK_TicketMessage_SupportTicket_TicketId` FOREIGN KEY (`TicketId`) REFERENCES `SupportTicket` (`TicketId`) ON DELETE CASCADE,
    CONSTRAINT `FK_TicketMessage_User_AuthorId` FOREIGN KEY (`AuthorId`) REFERENCES `User` (`UserId`) ON DELETE SET NULL
) CHARACTER SET=utf8mb4;


CREATE TABLE `AssessDirection` (
    `AssessDirectionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `EvaluationDate` datetime(6) NOT NULL,
    `Description` longtext CHARACTER SET utf8mb4 NULL,
    `State` longtext CHARACTER SET utf8mb4 NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `HandMode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Hand` varchar(10) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_AssessDirection` PRIMARY KEY (`AssessDirectionId`),
    CONSTRAINT `FK_AssessDirection_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
    CONSTRAINT `FK_AssessDirection_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `AssessStrength` (
    `AssessStrengthId` char(36) COLLATE ascii_general_ci NOT NULL,
    `EvaluationDate` datetime(6) NOT NULL,
    `Description` longtext CHARACTER SET utf8mb4 NULL,
    `State` longtext CHARACTER SET utf8mb4 NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `HandMode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Hand` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Source` varchar(20) CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_AssessStrength` PRIMARY KEY (`AssessStrengthId`),
    CONSTRAINT `FK_AssessStrength_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
    CONSTRAINT `FK_AssessStrength_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `DailyWellness` (
    `DailyWellnessId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NULL,
    `AssessmentDate` datetime(6) NOT NULL,
    `ScaleVersion` int NOT NULL DEFAULT 1,
    `Sleep` int NOT NULL,
    `Stress` int NOT NULL,
    `Fatigue` int NOT NULL,
    `MusclePain` int NOT NULL,
    `Mood` int NOT NULL,
    `TotalScore` int NOT NULL,
    `AverageScore` double NOT NULL,
    `ReadinessLevel` varchar(10) CHARACTER SET utf8mb4 NULL,
    `VetoApplied` tinyint(1) NOT NULL,
    `Observations` longtext CHARACTER SET utf8mb4 NULL,
    `FollowUpJson` longtext CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_DailyWellness` PRIMARY KEY (`DailyWellnessId`),
    CONSTRAINT `FK_DailyWellness_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE SET NULL,
    CONSTRAINT `FK_DailyWellness_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `Macrocycle` (
    `MacrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteName` longtext CHARACTER SET utf8mb4 NOT NULL,
    `Name` longtext CHARACTER SET utf8mb4 NOT NULL,
    `StartDate` datetime(6) NOT NULL,
    `EndDate` datetime(6) NOT NULL,
    `Notes` longtext CHARACTER SET utf8mb4 NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    `ArchivedAt` datetime(6) NULL,
    `PendingEditorId` char(36) COLLATE ascii_general_ci NULL,
    `PendingEditorAt` datetime(6) NULL,
    CONSTRAINT `PK_Macrocycle` PRIMARY KEY (`MacrocycleId`),
    CONSTRAINT `FK_Macrocycle_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
    CONSTRAINT `FK_Macrocycle_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE,
    CONSTRAINT `FK_Macrocycle_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `SaremasEvaluation` (
    `SaremasEvaluationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Description` longtext CHARACTER SET utf8mb4 NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `EvaluationDate` datetime(6) NOT NULL,
    `State` longtext CHARACTER SET utf8mb4 NULL,
    `TotalScore` int NULL,
    `AverageScore` double NULL,
    `HandMode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Hand` varchar(10) CHARACTER SET utf8mb4 NULL,
    `TemplateId` char(36) COLLATE ascii_general_ci NULL,
    `TemplateName` varchar(120) CHARACTER SET utf8mb4 NULL,
    `PlanJson` text CHARACTER SET utf8mb4 NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_SaremasEvaluation` PRIMARY KEY (`SaremasEvaluationId`),
    CONSTRAINT `FK_SaremasEvaluation_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
    CONSTRAINT `FK_SaremasEvaluation_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `TeamUser` (
    `IdTeamUser` char(36) COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TeamId` char(36) COLLATE ascii_general_ci NOT NULL,
    `DateCreation` datetime(6) NOT NULL,
    `Status` tinyint(1) NOT NULL,
    CONSTRAINT `PK_TeamUser` PRIMARY KEY (`IdTeamUser`),
    CONSTRAINT `FK_TeamUser_Team_TeamId` FOREIGN KEY (`TeamId`) REFERENCES `Team` (`TeamId`) ON DELETE CASCADE,
    CONSTRAINT `FK_TeamUser_User_UserId` FOREIGN KEY (`UserId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `AthletesToEvaluatedDirection` (
    `AthletesToEvaluatedDirectionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AssessDirectionId` char(36) COLLATE ascii_general_ci NOT NULL,
    CONSTRAINT `PK_AthletesToEvaluatedDirection` PRIMARY KEY (`AthletesToEvaluatedDirectionId`),
    CONSTRAINT `FK_AthletesToEvaluatedDirection_AssessDirection_AssessDirection~` FOREIGN KEY (`AssessDirectionId`) REFERENCES `AssessDirection` (`AssessDirectionId`) ON DELETE CASCADE,
    CONSTRAINT `FK_AthletesToEvaluatedDirection_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE,
    CONSTRAINT `FK_AthletesToEvaluatedDirection_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `DirectionStatistics` (
    `DirectionStatisticsId` char(36) COLLATE ascii_general_ci NOT NULL,
    `EffectivenessPercentage` double NOT NULL,
    `AccuracyPercentage` double NOT NULL,
    `EffectiveThrow` int NOT NULL,
    `FailedThrow` int NOT NULL,
    `ShortThrow` int NOT NULL,
    `MediumThrow` int NOT NULL,
    `LongThrow` double NOT NULL,
    `ShortEffectivenessPercentage` double NOT NULL,
    `MediumEffectivenessPercentage` double NOT NULL,
    `LongEffectivenessPercentage` double NOT NULL,
    `ShortThrowAccuracy` int NOT NULL,
    `MediumThrowAccuracy` int NOT NULL,
    `LongThrowAccuracy` int NOT NULL,
    `ShortAccuracyPercentage` double NOT NULL,
    `MediumAccuracyPercentage` double NOT NULL,
    `LongAccuracyPercentage` double NOT NULL,
    `TotalDeviatedRight` int NOT NULL,
    `TotalDeviatedLeft` int NOT NULL,
    `DeviatedRightPercentage` double NOT NULL,
    `DeviatedLeftPercentage` double NOT NULL,
    `ShortDeviatedRight` int NOT NULL,
    `ShortDeviatedLeft` int NOT NULL,
    `MediumDeviatedRight` int NOT NULL,
    `MediumDeviatedLeft` int NOT NULL,
    `LongDeviatedRight` int NOT NULL,
    `LongDeviatedLeft` int NOT NULL,
    `AssessDirectionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    CONSTRAINT `PK_DirectionStatistics` PRIMARY KEY (`DirectionStatisticsId`),
    CONSTRAINT `FK_DirectionStatistics_AssessDirection_AssessDirectionId` FOREIGN KEY (`AssessDirectionId`) REFERENCES `AssessDirection` (`AssessDirectionId`) ON DELETE CASCADE,
    CONSTRAINT `FK_DirectionStatistics_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `EvaluationDetailDirection` (
    `EvaluationDetailDirectionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `BoxNumber` int NOT NULL,
    `ThrowOrder` int NOT NULL,
    `TargetDistance` decimal(65,30) NULL,
    `ScoreObtained` decimal(65,30) NULL,
    `Observations` longtext CHARACTER SET utf8mb4 NULL,
    `Status` tinyint(1) NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AssessDirectionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    `CoordinateX` double NOT NULL,
    `CoordinateY` double NOT NULL,
    `DeviatedRight` tinyint(1) NOT NULL,
    `DeviatedLeft` tinyint(1) NOT NULL,
    `IsStrength` tinyint(1) NOT NULL,
    `IsCadence` tinyint(1) NOT NULL,
    `IsDirection` tinyint(1) NOT NULL,
    `IsTrajectory` tinyint(1) NOT NULL,
    `Hand` varchar(10) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_EvaluationDetailDirection` PRIMARY KEY (`EvaluationDetailDirectionId`),
    CONSTRAINT `FK_EvaluationDetailDirection_AssessDirection_AssessDirectionId` FOREIGN KEY (`AssessDirectionId`) REFERENCES `AssessDirection` (`AssessDirectionId`) ON DELETE CASCADE,
    CONSTRAINT `FK_EvaluationDetailDirection_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `AthletesToEvaluated` (
    `AthletesToEvaluatedId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CoachId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AssessStrengthId` char(36) COLLATE ascii_general_ci NOT NULL,
    CONSTRAINT `PK_AthletesToEvaluated` PRIMARY KEY (`AthletesToEvaluatedId`),
    CONSTRAINT `FK_AthletesToEvaluated_AssessStrength_AssessStrengthId` FOREIGN KEY (`AssessStrengthId`) REFERENCES `AssessStrength` (`AssessStrengthId`) ON DELETE CASCADE,
    CONSTRAINT `FK_AthletesToEvaluated_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE,
    CONSTRAINT `FK_AthletesToEvaluated_User_CoachId` FOREIGN KEY (`CoachId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `EvaluationDetailStrength` (
    `EvaluationDetailStrengthId` char(36) COLLATE ascii_general_ci NOT NULL,
    `BoxNumber` int NOT NULL,
    `ThrowOrder` int NOT NULL,
    `TargetDistance` decimal(65,30) NULL,
    `ScoreObtained` decimal(65,30) NULL,
    `Observations` longtext CHARACTER SET utf8mb4 NULL,
    `Status` tinyint(1) NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AssessStrengthId` char(36) COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    `CoordinateX` double NOT NULL,
    `CoordinateY` double NOT NULL,
    `IsStrength` tinyint(1) NOT NULL,
    `IsCadence` tinyint(1) NOT NULL,
    `IsDirection` tinyint(1) NOT NULL,
    `IsTrajectory` tinyint(1) NOT NULL,
    `Hand` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Deviation` int NULL,
    CONSTRAINT `PK_EvaluationDetailStrength` PRIMARY KEY (`EvaluationDetailStrengthId`),
    CONSTRAINT `FK_EvaluationDetailStrength_AssessStrength_AssessStrengthId` FOREIGN KEY (`AssessStrengthId`) REFERENCES `AssessStrength` (`AssessStrengthId`) ON DELETE CASCADE,
    CONSTRAINT `FK_EvaluationDetailStrength_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `StrengthStatistics` (
    `StrengthStatisticsId` char(36) COLLATE ascii_general_ci NOT NULL,
    `EffectivenessPercentage` double NOT NULL,
    `AccuracyPercentage` double NOT NULL,
    `EffectiveThrow` int NOT NULL,
    `FailedThrow` int NOT NULL,
    `ShortThrow` int NOT NULL,
    `MediumThrow` int NOT NULL,
    `LongThrow` double NOT NULL,
    `ShortEffectivenessPercentage` double NOT NULL,
    `MediumEffectivenessPercentage` double NOT NULL,
    `LongEffectivenessPercentage` double NOT NULL,
    `ShortThrowAccuracy` int NOT NULL,
    `MediumThrowAccuracy` int NOT NULL,
    `LongThrowAccuracy` int NOT NULL,
    `ShortAccuracyPercentage` double NOT NULL,
    `MediumAccuracyPercentage` double NOT NULL,
    `LongAccuracyPercentage` double NOT NULL,
    `AssessStrengthId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    CONSTRAINT `PK_StrengthStatistics` PRIMARY KEY (`StrengthStatisticsId`),
    CONSTRAINT `FK_StrengthStatistics_AssessStrength_AssessStrengthId` FOREIGN KEY (`AssessStrengthId`) REFERENCES `AssessStrength` (`AssessStrengthId`) ON DELETE CASCADE,
    CONSTRAINT `FK_StrengthStatistics_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `MacrocycleEvent` (
    `MacrocycleEventId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MacrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` longtext CHARACTER SET utf8mb4 NOT NULL,
    `Type` longtext CHARACTER SET utf8mb4 NOT NULL,
    `Level` varchar(50) CHARACTER SET utf8mb4 NULL,
    `StartDate` datetime(6) NOT NULL,
    `EndDate` datetime(6) NOT NULL,
    `Location` longtext CHARACTER SET utf8mb4 NULL,
    `PlaceCode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Notes` longtext CHARACTER SET utf8mb4 NULL,
    `TeamEventId` char(36) COLLATE ascii_general_ci NULL,
    CONSTRAINT `PK_MacrocycleEvent` PRIMARY KEY (`MacrocycleEventId`),
    CONSTRAINT `FK_MacrocycleEvent_Macrocycle_MacrocycleId` FOREIGN KEY (`MacrocycleId`) REFERENCES `Macrocycle` (`MacrocycleId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `MacrocyclePeriod` (
    `MacrocyclePeriodId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MacrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` longtext CHARACTER SET utf8mb4 NOT NULL,
    `Type` longtext CHARACTER SET utf8mb4 NOT NULL,
    `StageCode` varchar(10) CHARACTER SET utf8mb4 NULL,
    `StartDate` datetime(6) NOT NULL,
    `EndDate` datetime(6) NOT NULL,
    `Weeks` int NOT NULL,
    CONSTRAINT `PK_MacrocyclePeriod` PRIMARY KEY (`MacrocyclePeriodId`),
    CONSTRAINT `FK_MacrocyclePeriod_Macrocycle_MacrocycleId` FOREIGN KEY (`MacrocycleId`) REFERENCES `Macrocycle` (`MacrocycleId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `Mesocycle` (
    `MesocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MacrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Number` int NOT NULL,
    `Name` longtext CHARACTER SET utf8mb4 NOT NULL,
    `Type` longtext CHARACTER SET utf8mb4 NOT NULL,
    `StartDate` datetime(6) NOT NULL,
    `EndDate` datetime(6) NOT NULL,
    `Weeks` int NOT NULL,
    `Objective` longtext CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_Mesocycle` PRIMARY KEY (`MesocycleId`),
    CONSTRAINT `FK_Mesocycle_Macrocycle_MacrocycleId` FOREIGN KEY (`MacrocycleId`) REFERENCES `Macrocycle` (`MacrocycleId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `Microcycle` (
    `MicrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MacrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MicrocycleTypeId` char(36) COLLATE ascii_general_ci NULL,
    `Number` int NOT NULL,
    `WeekNumber` int NOT NULL,
    `StartDate` datetime(6) NOT NULL,
    `EndDate` datetime(6) NOT NULL,
    `Type` longtext CHARACTER SET utf8mb4 NOT NULL,
    `PeriodName` longtext CHARACTER SET utf8mb4 NULL,
    `MesocycleName` longtext CHARACTER SET utf8mb4 NULL,
    `HasPeakPerformance` tinyint(1) NOT NULL,
    `LoadPercentage` double NOT NULL,
    `TrainingDistribution` text CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_Microcycle` PRIMARY KEY (`MicrocycleId`),
    CONSTRAINT `FK_Microcycle_Macrocycle_MacrocycleId` FOREIGN KEY (`MacrocycleId`) REFERENCES `Macrocycle` (`MacrocycleId`) ON DELETE CASCADE,
    CONSTRAINT `FK_Microcycle_MicrocycleType_MicrocycleTypeId` FOREIGN KEY (`MicrocycleTypeId`) REFERENCES `MicrocycleType` (`MicrocycleTypeId`) ON DELETE SET NULL
) CHARACTER SET=utf8mb4;


CREATE TABLE `SaremasAthleteEvaluation` (
    `SaremasAthleteEvaluationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `SaremasEvalId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteName` longtext CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_SaremasAthleteEvaluation` PRIMARY KEY (`SaremasAthleteEvaluationId`),
    CONSTRAINT `FK_SaremasAthleteEvaluation_SaremasEvaluation_SaremasEvalId` FOREIGN KEY (`SaremasEvalId`) REFERENCES `SaremasEvaluation` (`SaremasEvaluationId`) ON DELETE CASCADE,
    CONSTRAINT `FK_SaremasAthleteEvaluation_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `SaremasThrow` (
    `SaremasThrowId` char(36) COLLATE ascii_general_ci NOT NULL,
    `SaremasEvalId` char(36) COLLATE ascii_general_ci NOT NULL,
    `AthleteId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ThrowNumber` int NOT NULL,
    `Diagonal` longtext CHARACTER SET utf8mb4 NOT NULL,
    `TechnicalComponent` longtext CHARACTER SET utf8mb4 NOT NULL,
    `ScoreObtained` int NOT NULL,
    `ScoreValue` double NULL,
    `Observations` longtext CHARACTER SET utf8mb4 NULL,
    `FailureTags` longtext CHARACTER SET utf8mb4 NULL,
    `Status` tinyint(1) NOT NULL,
    `WhiteBallX` double NULL,
    `WhiteBallY` double NULL,
    `ColorBallX` double NULL,
    `ColorBallY` double NULL,
    `EstimatedDistance` double NULL,
    `LaunchPointX` double NULL,
    `LaunchPointY` double NULL,
    `DistanceToLaunchPoint` double NULL,
    `PositionX` double NULL,
    `PositionY` double NULL,
    `Timestamp` datetime(6) NOT NULL,
    `Hand` varchar(10) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_SaremasThrow` PRIMARY KEY (`SaremasThrowId`),
    CONSTRAINT `FK_SaremasThrow_SaremasEvaluation_SaremasEvalId` FOREIGN KEY (`SaremasEvalId`) REFERENCES `SaremasEvaluation` (`SaremasEvaluationId`) ON DELETE CASCADE,
    CONSTRAINT `FK_SaremasThrow_User_AthleteId` FOREIGN KEY (`AthleteId`) REFERENCES `User` (`UserId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `MicrocycleDay` (
    `MicrocycleDayId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MicrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `DayOfWeek` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `ThrowPercentage` double NOT NULL,
    `IsCustom` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_MicrocycleDay` PRIMARY KEY (`MicrocycleDayId`),
    CONSTRAINT `FK_MicrocycleDay_Microcycle_MicrocycleId` FOREIGN KEY (`MicrocycleId`) REFERENCES `Microcycle` (`MicrocycleId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `TrainingSession` (
    `TrainingSessionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `MicrocycleId` char(36) COLLATE ascii_general_ci NOT NULL,
    `DayOfWeek` longtext CHARACTER SET utf8mb4 NOT NULL,
    `Duration` int NOT NULL,
    `Status` longtext CHARACTER SET utf8mb4 NOT NULL,
    `StartTime` datetime(6) NULL,
    `EndTime` datetime(6) NULL,
    `PhotoEvidence1` longtext CHARACTER SET utf8mb4 NULL,
    `PhotoEvidence2` longtext CHARACTER SET utf8mb4 NULL,
    `PhotoEvidence3` longtext CHARACTER SET utf8mb4 NULL,
    `PhotoEvidence4` longtext CHARACTER SET utf8mb4 NULL,
    `StartLatitude` double NULL,
    `StartLongitude` double NULL,
    `StartDistanceMeters` double NULL,
    `StartFatigueRpe` int NULL,
    `Sequence` int NULL,
    `StartWellbeing` int NULL,
    `EndFatigueRpe` int NULL,
    `EndWellbeing` int NULL,
    `AssistantStartFatigue` int NULL,
    `AssistantStartWellbeing` int NULL,
    `AssistantEndFatigue` int NULL,
    `AssistantEndWellbeing` int NULL,
    `PausedAt` datetime(6) NULL,
    `PausedSeconds` int NOT NULL,
    `AthleteRpe` int NULL,
    `PlannedRpe` int NULL,
    `PlannedRpeAt` datetime(6) NULL,
    `StartedByCoachId` char(36) COLLATE ascii_general_ci NULL,
    `ScheduledTime` varchar(5) CHARACTER SET utf8mb4 NULL,
    `AthleteSatisfaction` int NULL,
    `AthleteFeedback` text CHARACTER SET utf8mb4 NULL,
    `FeedbackAt` datetime(6) NULL,
    `ThrowPercentage` double NOT NULL,
    `TotalThrowsBase` int NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_TrainingSession` PRIMARY KEY (`TrainingSessionId`),
    CONSTRAINT `FK_TrainingSession_Microcycle_MicrocycleId` FOREIGN KEY (`MicrocycleId`) REFERENCES `Microcycle` (`MicrocycleId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `SessionPart` (
    `SessionPartId` char(36) COLLATE ascii_general_ci NOT NULL,
    `TrainingSessionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` longtext CHARACTER SET utf8mb4 NOT NULL,
    `Order` int NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `QuizId` char(36) COLLATE ascii_general_ci NULL,
    `AthleteRpe` int NULL,
    `RpeAt` datetime(6) NULL,
    `PhotoEvidence` varchar(500) CHARACTER SET utf8mb4 NULL,
    `AthleteScore` int NULL,
    `PlayOrder` int NULL,
    `CoachRpe` int NULL,
    `CoachScore` int NULL,
    `CoachNote` varchar(500) CHARACTER SET utf8mb4 NULL,
    `CoachRatedAt` datetime(6) NULL,
    `CoachRatedById` char(36) COLLATE ascii_general_ci NULL,
    CONSTRAINT `PK_SessionPart` PRIMARY KEY (`SessionPartId`),
    CONSTRAINT `FK_SessionPart_TrainingSession_TrainingSessionId` FOREIGN KEY (`TrainingSessionId`) REFERENCES `TrainingSession` (`TrainingSessionId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


CREATE TABLE `SessionSection` (
    `SessionSectionId` char(36) COLLATE ascii_general_ci NOT NULL,
    `SessionPartId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Name` longtext CHARACTER SET utf8mb4 NOT NULL,
    `NumberOfThrows` int NOT NULL,
    `Status` longtext CHARACTER SET utf8mb4 NOT NULL,
    `IsOwnDiagonal` tinyint(1) NOT NULL,
    `StartTime` datetime(6) NULL,
    `EndTime` datetime(6) NULL,
    `Observation` text CHARACTER SET utf8mb4 NULL,
    `Modality` varchar(15) CHARACTER SET utf8mb4 NULL,
    `Box` int NULL,
    `BallColor` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Distance` varchar(10) CHARACTER SET utf8mb4 NULL,
    `RightHandPercent` int NULL,
    `Meters` double NULL,
    `Hits` int NULL,
    `CoachHits` int NULL,
    `CoachHitsAt` datetime(6) NULL,
    `SetGroupId` char(36) COLLATE ascii_general_ci NULL,
    `SetIndex` int NULL,
    `SetCount` int NULL,
    `SetSize` int NULL,
    `JackX` int NULL,
    `JackY` int NULL,
    `PlayJson` longtext CHARACTER SET utf8mb4 NULL,
    `GoalMode` longtext CHARACTER SET utf8mb4 NULL,
    `MinHits` int NULL,
    `TargetHits` int NULL,
    `PlannedThrows` int NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NULL,
    CONSTRAINT `PK_SessionSection` PRIMARY KEY (`SessionSectionId`),
    CONSTRAINT `FK_SessionSection_SessionPart_SessionPartId` FOREIGN KEY (`SessionPartId`) REFERENCES `SessionPart` (`SessionPartId`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;


INSERT INTO `ModuleError` (`ModuleErrorId`, `Description`, `Name`)
VALUES ('00000000-0000-0000-0000-0000000000a1', 'Módulo general', 'General');


INSERT INTO `NotificationType` (`NotificationTypeId`, `CreatedAt`, `Description`, `Name`, `Status`, `UpdatedAt`)
VALUES ('00000000-0000-0000-0000-0000000000b1', TIMESTAMP '2024-01-01 00:00:00', 'Notificación general', 'General', TRUE, NULL),
('00000000-0000-0000-0000-0000000000b2', TIMESTAMP '2024-01-01 00:00:00', 'Invitación para unirse a un equipo', 'Invitación a equipo', TRUE, NULL);


INSERT INTO `Rol` (`RolId`, `Description`)
VALUES ('00000000-0000-0000-0000-000000000001', 'Admin'),
('00000000-0000-0000-0000-000000000002', 'Coach'),
('00000000-0000-0000-0000-000000000003', 'Atleta'),
('00000000-0000-0000-0000-000000000004', 'Soporte');


CREATE INDEX `IX_Achievement_EventId` ON `Achievement` (`EventId`);


CREATE INDEX `IX_AssessDirection_CoachId` ON `AssessDirection` (`CoachId`);


CREATE INDEX `IX_AssessDirection_TeamId` ON `AssessDirection` (`TeamId`);


CREATE INDEX `IX_AssessStrength_CoachId` ON `AssessStrength` (`CoachId`);


CREATE INDEX `IX_AssessStrength_TeamId` ON `AssessStrength` (`TeamId`);


CREATE INDEX `IX_AthletesToEvaluated_AssessStrengthId` ON `AthletesToEvaluated` (`AssessStrengthId`);


CREATE INDEX `IX_AthletesToEvaluated_AthleteId` ON `AthletesToEvaluated` (`AthleteId`);


CREATE INDEX `IX_AthletesToEvaluated_CoachId` ON `AthletesToEvaluated` (`CoachId`);


CREATE INDEX `IX_AthletesToEvaluatedDirection_AssessDirectionId` ON `AthletesToEvaluatedDirection` (`AssessDirectionId`);


CREATE INDEX `IX_AthletesToEvaluatedDirection_AthleteId` ON `AthletesToEvaluatedDirection` (`AthleteId`);


CREATE INDEX `IX_AthletesToEvaluatedDirection_CoachId` ON `AthletesToEvaluatedDirection` (`CoachId`);


CREATE INDEX `IX_BocciaBallCalibration_BocciaBallId` ON `BocciaBallCalibration` (`BocciaBallId`);


CREATE INDEX `IX_CoachMicrocycleTypeDistribution_CoachId` ON `CoachMicrocycleTypeDistribution` (`CoachId`);


CREATE INDEX `IX_CoachMicrocycleTypeDistribution_MicrocycleTypeId` ON `CoachMicrocycleTypeDistribution` (`MicrocycleTypeId`);


CREATE UNIQUE INDEX `IX_DailyWellness_AthleteId_AssessmentDate` ON `DailyWellness` (`AthleteId`, `AssessmentDate`);


CREATE INDEX `IX_DailyWellness_TeamId` ON `DailyWellness` (`TeamId`);


CREATE INDEX `IX_DirectionStatistics_AssessDirectionId` ON `DirectionStatistics` (`AssessDirectionId`);


CREATE INDEX `IX_DirectionStatistics_AthleteId` ON `DirectionStatistics` (`AthleteId`);


CREATE INDEX `IX_EvaluationDetailDirection_AssessDirectionId` ON `EvaluationDetailDirection` (`AssessDirectionId`);


CREATE INDEX `IX_EvaluationDetailDirection_AthleteId` ON `EvaluationDetailDirection` (`AthleteId`);


CREATE INDEX `IX_EvaluationDetailStrength_AssessStrengthId` ON `EvaluationDetailStrength` (`AssessStrengthId`);


CREATE INDEX `IX_EvaluationDetailStrength_AthleteId` ON `EvaluationDetailStrength` (`AthleteId`);


CREATE INDEX `IX_Event_LevelEventId` ON `Event` (`LevelEventId`);


CREATE INDEX `IX_Event_UserId` ON `Event` (`UserId`);


CREATE INDEX `IX_LogError_ModuleErrorId` ON `LogError` (`ModuleErrorId`);


CREATE INDEX `IX_Macrocycle_AthleteId` ON `Macrocycle` (`AthleteId`);


CREATE INDEX `IX_Macrocycle_CoachId` ON `Macrocycle` (`CoachId`);


CREATE INDEX `IX_Macrocycle_TeamId` ON `Macrocycle` (`TeamId`);


CREATE INDEX `IX_MacrocycleEvent_MacrocycleId` ON `MacrocycleEvent` (`MacrocycleId`);


CREATE INDEX `IX_MacrocyclePeriod_MacrocycleId` ON `MacrocyclePeriod` (`MacrocycleId`);


CREATE INDEX `IX_Mesocycle_MacrocycleId` ON `Mesocycle` (`MacrocycleId`);


CREATE INDEX `IX_Microcycle_MacrocycleId` ON `Microcycle` (`MacrocycleId`);


CREATE INDEX `IX_Microcycle_MicrocycleTypeId` ON `Microcycle` (`MicrocycleTypeId`);


CREATE INDEX `IX_MicrocycleDay_MicrocycleId` ON `MicrocycleDay` (`MicrocycleId`);


CREATE INDEX `IX_MicrocycleTypeDayDefault_CoachId` ON `MicrocycleTypeDayDefault` (`CoachId`);


CREATE INDEX `IX_MicrocycleTypeDayDefault_MicrocycleTypeId` ON `MicrocycleTypeDayDefault` (`MicrocycleTypeId`);


CREATE INDEX `IX_NotificationMessage_NotificationTypeId` ON `NotificationMessage` (`NotificationTypeId`);


CREATE INDEX `IX_NotificationMessage_ReceiverId` ON `NotificationMessage` (`ReceiverId`);


CREATE INDEX `IX_NotificationMessage_SenderId` ON `NotificationMessage` (`SenderId`);


CREATE INDEX `IX_Payment_SubscriptionId` ON `Payment` (`SubscriptionId`);


CREATE INDEX `IX_Payment_UserId` ON `Payment` (`UserId`);


CREATE INDEX `IX_Pqrs_AssignedToId` ON `Pqrs` (`AssignedToId`);


CREATE UNIQUE INDEX `IX_Pqrs_FilingNumber` ON `Pqrs` (`FilingNumber`);


CREATE INDEX `IX_Pqrs_RequesterId` ON `Pqrs` (`RequesterId`);


CREATE INDEX `IX_Pqrs_Status_DueDate` ON `Pqrs` (`Status`, `DueDate`);


CREATE INDEX `IX_PqrsEvent_AuthorId` ON `PqrsEvent` (`AuthorId`);


CREATE INDEX `IX_PqrsEvent_PqrsId_CreatedAt` ON `PqrsEvent` (`PqrsId`, `CreatedAt`);


CREATE INDEX `IX_QuizItem_QuizId` ON `QuizItem` (`QuizId`);


CREATE INDEX `IX_RefreshToken_FamilyId` ON `RefreshToken` (`FamilyId`);


CREATE UNIQUE INDEX `IX_RefreshToken_TokenHash` ON `RefreshToken` (`TokenHash`);


CREATE INDEX `IX_RefreshToken_UserId` ON `RefreshToken` (`UserId`);


CREATE INDEX `IX_SaremasAthleteEvaluation_AthleteId` ON `SaremasAthleteEvaluation` (`AthleteId`);


CREATE INDEX `IX_SaremasAthleteEvaluation_SaremasEvalId` ON `SaremasAthleteEvaluation` (`SaremasEvalId`);


CREATE INDEX `IX_SaremasEvaluation_CoachId` ON `SaremasEvaluation` (`CoachId`);


CREATE INDEX `IX_SaremasEvaluation_TeamId` ON `SaremasEvaluation` (`TeamId`);


CREATE INDEX `IX_SaremasThrow_AthleteId` ON `SaremasThrow` (`AthleteId`);


CREATE INDEX `IX_SaremasThrow_SaremasEvalId` ON `SaremasThrow` (`SaremasEvalId`);


CREATE UNIQUE INDEX `IX_Session_UserId` ON `Session` (`UserId`);


CREATE INDEX `IX_SessionPart_TrainingSessionId` ON `SessionPart` (`TrainingSessionId`);


CREATE INDEX `IX_SessionSection_SessionPartId` ON `SessionSection` (`SessionPartId`);


CREATE INDEX `IX_StrengthStatistics_AssessStrengthId` ON `StrengthStatistics` (`AssessStrengthId`);


CREATE INDEX `IX_StrengthStatistics_AthleteId` ON `StrengthStatistics` (`AthleteId`);


CREATE INDEX `IX_Subscription_SubscriptionTypeId` ON `Subscription` (`SubscriptionTypeId`);


CREATE INDEX `IX_Subscription_UserId` ON `Subscription` (`UserId`);


CREATE INDEX `IX_SupportTicket_AssignedToId` ON `SupportTicket` (`AssignedToId`);


CREATE INDEX `IX_SupportTicket_RequesterId` ON `SupportTicket` (`RequesterId`);


CREATE INDEX `IX_SupportTicket_Status_Priority` ON `SupportTicket` (`Status`, `Priority`);


CREATE UNIQUE INDEX `IX_SupportTicket_TicketNumber` ON `SupportTicket` (`TicketNumber`);


CREATE INDEX `IX_Team_CoachId` ON `Team` (`CoachId`);


CREATE INDEX `IX_TeamMacrocycleEvent_TeamMacrocycleId` ON `TeamMacrocycleEvent` (`TeamMacrocycleId`);


CREATE INDEX `IX_TeamMacrocycleLink_TeamMacrocycleId` ON `TeamMacrocycleLink` (`TeamMacrocycleId`);


CREATE INDEX `IX_TeamUser_TeamId` ON `TeamUser` (`TeamId`);


CREATE INDEX `IX_TeamUser_UserId` ON `TeamUser` (`UserId`);


CREATE INDEX `IX_TicketMessage_AuthorId` ON `TicketMessage` (`AuthorId`);


CREATE INDEX `IX_TicketMessage_TicketId_CreatedAt` ON `TicketMessage` (`TicketId`, `CreatedAt`);


CREATE INDEX `IX_TrainingSession_MicrocycleId` ON `TrainingSession` (`MicrocycleId`);


CREATE INDEX `IX_UserRol_RolId` ON `UserRol` (`RolId`);


CREATE INDEX `IX_UserRol_UserId` ON `UserRol` (`UserId`);


