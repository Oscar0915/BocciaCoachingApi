START TRANSACTION;
DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    ALTER TABLE `User` ADD `DisabledAt` datetime(6) NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    ALTER TABLE `User` ADD `DisabledReason` varchar(250) CHARACTER SET utf8mb4 NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    ALTER TABLE `User` ADD `LastLoginAt` datetime(6) NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    ALTER TABLE `User` ADD `MustChangePassword` tinyint(1) NOT NULL DEFAULT FALSE;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE TABLE `CaseSequence` (
        `Prefix` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
        `Year` int NOT NULL,
        `LastValue` int NOT NULL,
        CONSTRAINT `PK_CaseSequence` PRIMARY KEY (`Prefix`, `Year`)
    ) CHARACTER SET=utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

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

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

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

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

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

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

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

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    INSERT INTO `Rol` (`RolId`, `Description`)
    VALUES ('00000000-0000-0000-0000-000000000004', 'Soporte');

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE INDEX `IX_Pqrs_AssignedToId` ON `Pqrs` (`AssignedToId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE UNIQUE INDEX `IX_Pqrs_FilingNumber` ON `Pqrs` (`FilingNumber`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE INDEX `IX_Pqrs_RequesterId` ON `Pqrs` (`RequesterId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE INDEX `IX_Pqrs_Status_DueDate` ON `Pqrs` (`Status`, `DueDate`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE INDEX `IX_PqrsEvent_AuthorId` ON `PqrsEvent` (`AuthorId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE INDEX `IX_PqrsEvent_PqrsId_CreatedAt` ON `PqrsEvent` (`PqrsId`, `CreatedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE INDEX `IX_SupportTicket_AssignedToId` ON `SupportTicket` (`AssignedToId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE INDEX `IX_SupportTicket_RequesterId` ON `SupportTicket` (`RequesterId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE INDEX `IX_SupportTicket_Status_Priority` ON `SupportTicket` (`Status`, `Priority`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE UNIQUE INDEX `IX_SupportTicket_TicketNumber` ON `SupportTicket` (`TicketNumber`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE INDEX `IX_TicketMessage_AuthorId` ON `TicketMessage` (`AuthorId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    CREATE INDEX `IX_TicketMessage_TicketId_CreatedAt` ON `TicketMessage` (`TicketId`, `CreatedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261130170256_BackOfficeSupport') THEN

    INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
    VALUES ('20261130170256_BackOfficeSupport', '9.0.8');

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

COMMIT;

