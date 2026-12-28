-- SAREMAS+: puntaje exacto (0-5 con decimales) del control de 0 a 100 %.
-- La API también crea esta columna al arrancar (StatisticsMaintenanceService);
-- si ya existe, MySQL devuelve "Duplicate column name": puedes ignorarlo.

ALTER TABLE `SaremasThrow` ADD COLUMN `ScoreValue` double NULL; -- null = solo se guardó el entero
