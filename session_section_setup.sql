-- Montaje de cada ejercicio de la sesión en la cancha.
-- La API también crea estas columnas al arrancar (StatisticsMaintenanceService);
-- este script es por si prefieres aplicarlo a mano. Si una columna ya existe, MySQL
-- devuelve "Duplicate column name": puedes ignorar ese error.

ALTER TABLE `SessionSection` ADD COLUMN `Modality`         varchar(15) NULL; -- individual | pares | equipos
ALTER TABLE `SessionSection` ADD COLUMN `Box`              int NULL;         -- cajón 1-6
ALTER TABLE `SessionSection` ADD COLUMN `BallColor`        varchar(10) NULL; -- roja | azul
ALTER TABLE `SessionSection` ADD COLUMN `Distance`         varchar(10) NULL; -- corta | media | larga
ALTER TABLE `SessionSection` ADD COLUMN `RightHandPercent` int NULL;         -- % mano derecha (resto izquierda)
