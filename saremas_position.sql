-- SAREMAS+: posición de la cancha marcada para cada grupo de 6 lanzamientos.
-- La API también crea estas columnas al arrancar (StatisticsMaintenanceService);
-- si alguna ya existe, MySQL devuelve "Duplicate column name": puedes ignorarlo.

ALTER TABLE `SaremasThrow` ADD COLUMN `PositionX` double NULL; -- metros, ancho de la cancha (0-6)
ALTER TABLE `SaremasThrow` ADD COLUMN `PositionY` double NULL; -- metros, largo de la cancha (0-12,5)
