-- Imágenes adjuntas a los tickets de soporte.
-- La API también la crea sola al iniciar (StatisticsMaintenanceService), este script es por si
-- se prefiere crearla a mano.
CREATE TABLE IF NOT EXISTS `TicketAttachment` (
    `AttachmentId`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    `TicketId`        char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    `TicketMessageId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
    `FileName`        varchar(200) NOT NULL,
    `ContentType`     varchar(50) NOT NULL,
    `SizeBytes`       bigint NOT NULL,
    `DataBase64`      longtext NOT NULL,
    `UploadedById`    char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
    `CreatedAt`       datetime(6) NOT NULL,
    PRIMARY KEY (`AttachmentId`),
    INDEX `IX_TicketAttachment_TicketId` (`TicketId`),
    INDEX `IX_TicketAttachment_TicketMessageId` (`TicketMessageId`)
) CHARACTER SET = utf8mb4;
