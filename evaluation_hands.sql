-- Evaluaciones con una sola mano o con ambas manos (simultánea).
-- La API también crea estas columnas al arrancar (StatisticsMaintenanceService);
-- si alguna ya existe, MySQL devuelve "Duplicate column name": puedes ignorarlo.

ALTER TABLE `AssessStrength`    ADD COLUMN `HandMode` varchar(10) NULL; -- una | ambas
ALTER TABLE `AssessStrength`    ADD COLUMN `Hand`     varchar(10) NULL; -- derecha | izquierda (con una mano)
ALTER TABLE `AssessDirection`   ADD COLUMN `HandMode` varchar(10) NULL;
ALTER TABLE `AssessDirection`   ADD COLUMN `Hand`     varchar(10) NULL;
ALTER TABLE `SaremasEvaluation` ADD COLUMN `HandMode` varchar(10) NULL;
ALTER TABLE `SaremasEvaluation` ADD COLUMN `Hand`     varchar(10) NULL;

ALTER TABLE `EvaluationDetailStrength`  ADD COLUMN `Hand` varchar(10) NULL; -- mano de cada lanzamiento
ALTER TABLE `EvaluationDetailDirection` ADD COLUMN `Hand` varchar(10) NULL;
ALTER TABLE `SaremasThrow`              ADD COLUMN `Hand` varchar(10) NULL;
