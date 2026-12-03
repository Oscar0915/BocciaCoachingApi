-- =============================================================================
-- Recalculo de las estadisticas de las pruebas de fuerza y de direccion
-- =============================================================================
-- Ejecutar UNA vez en MySQL al desplegar la version de la API que guarda los
-- porcentajes en escala 0-100 (Utils/StrengthStatsCalculator.cs).
--
-- Que corrige:
--  1. Los porcentajes se guardaban como fraccion 0-1 (0.725 en lugar de 72.5),
--     por eso el front tenia que multiplicar por 100.
--  2. LongEffectivenessPercentage se calculaba con division entera (LongThrow/12)
--     y casi siempre quedaba en 0.
--  3. Direccion: se calculaba en el lanzamiento 24 y con distancias exactas de
--     3, 6 y 9 m, pero la prueba tiene 36 lanzamientos entre 1.5 y 10 m.
--  4. Direccion: la app no marcaba hacia que lado se desviaba la bola. Se
--     deduce de la coordenada X registrada (vista del atleta: X < 50 es la
--     izquierda; la zona del jack, puntaje 5, es centro).
--
-- Rangos: corta 1.5-4 m, media 4.5-7 m, larga 7.5-10 m. Efectivo = puntaje >= 3.
-- Es idempotente: se puede ejecutar mas de una vez.
-- =============================================================================

START TRANSACTION;

-- ── 1) Desviacion de los lanzamientos de direccion ya registrados ───────────
UPDATE EvaluationDetailDirection
SET DeviatedLeft  = (ScoreObtained < 5 AND CoordinateX < 50),
    DeviatedRight = (ScoreObtained < 5 AND CoordinateX >= 50)
WHERE DeviatedLeft = 0 AND DeviatedRight = 0
  AND ScoreObtained IS NOT NULL
  AND CoordinateX > 0;

-- ── 2) Estadisticas de fuerza ───────────────────────────────────────────────
UPDATE StrengthStatistics s
JOIN (
    SELECT d.AssessStrengthId, d.AthleteId,
           COUNT(*)                                                    AS n,
           SUM(COALESCE(d.ScoreObtained,0))                            AS pts,
           SUM(COALESCE(d.ScoreObtained,0) >= 3)                       AS hits,
           SUM(d.TargetDistance BETWEEN 1.5 AND 4)                     AS nS,
           SUM(d.TargetDistance BETWEEN 4.5 AND 7)                     AS nM,
           SUM(d.TargetDistance BETWEEN 7.5 AND 10)                    AS nL,
           SUM(d.TargetDistance BETWEEN 1.5 AND 4  AND d.ScoreObtained >= 3) AS hS,
           SUM(d.TargetDistance BETWEEN 4.5 AND 7  AND d.ScoreObtained >= 3) AS hM,
           SUM(d.TargetDistance BETWEEN 7.5 AND 10 AND d.ScoreObtained >= 3) AS hL,
           SUM(CASE WHEN d.TargetDistance BETWEEN 1.5 AND 4  THEN COALESCE(d.ScoreObtained,0) ELSE 0 END) AS pS,
           SUM(CASE WHEN d.TargetDistance BETWEEN 4.5 AND 7  THEN COALESCE(d.ScoreObtained,0) ELSE 0 END) AS pM,
           SUM(CASE WHEN d.TargetDistance BETWEEN 7.5 AND 10 THEN COALESCE(d.ScoreObtained,0) ELSE 0 END) AS pL
    FROM EvaluationDetailStrength d
    GROUP BY d.AssessStrengthId, d.AthleteId
) a ON a.AssessStrengthId = s.AssessStrengthId AND a.AthleteId = s.AthleteId
SET s.EffectivenessPercentage       = ROUND(IF(a.n  > 0, a.pts * 100 / (a.n  * 5), 0), 2),
    s.AccuracyPercentage            = ROUND(IF(a.n  > 0, a.hits * 100 / a.n, 0), 2),
    s.EffectiveThrow                = a.hits,
    s.FailedThrow                   = a.n - a.hits,
    s.ShortThrow                    = a.hS,
    s.MediumThrow                   = a.hM,
    s.LongThrow                     = a.hL,
    s.ShortEffectivenessPercentage  = ROUND(IF(a.nS > 0, a.hS * 100 / a.nS, 0), 2),
    s.MediumEffectivenessPercentage = ROUND(IF(a.nM > 0, a.hM * 100 / a.nM, 0), 2),
    s.LongEffectivenessPercentage   = ROUND(IF(a.nL > 0, a.hL * 100 / a.nL, 0), 2),
    s.ShortThrowAccuracy            = a.pS,
    s.MediumThrowAccuracy           = a.pM,
    s.LongThrowAccuracy             = a.pL,
    s.ShortAccuracyPercentage       = ROUND(IF(a.nS > 0, a.pS * 100 / (a.nS * 5), 0), 2),
    s.MediumAccuracyPercentage      = ROUND(IF(a.nM > 0, a.pM * 100 / (a.nM * 5), 0), 2),
    s.LongAccuracyPercentage        = ROUND(IF(a.nL > 0, a.pL * 100 / (a.nL * 5), 0), 2);

-- ── 3) Estadisticas de direccion ────────────────────────────────────────────
UPDATE DirectionStatistics s
JOIN (
    SELECT d.AssessDirectionId, d.AthleteId,
           COUNT(*)                                                    AS n,
           SUM(COALESCE(d.ScoreObtained,0))                            AS pts,
           SUM(COALESCE(d.ScoreObtained,0) >= 3)                       AS hits,
           SUM(d.TargetDistance BETWEEN 1.5 AND 4)                     AS nS,
           SUM(d.TargetDistance BETWEEN 4.5 AND 7)                     AS nM,
           SUM(d.TargetDistance BETWEEN 7.5 AND 10)                    AS nL,
           SUM(d.TargetDistance BETWEEN 1.5 AND 4  AND d.ScoreObtained >= 3) AS hS,
           SUM(d.TargetDistance BETWEEN 4.5 AND 7  AND d.ScoreObtained >= 3) AS hM,
           SUM(d.TargetDistance BETWEEN 7.5 AND 10 AND d.ScoreObtained >= 3) AS hL,
           SUM(CASE WHEN d.TargetDistance BETWEEN 1.5 AND 4  THEN COALESCE(d.ScoreObtained,0) ELSE 0 END) AS pS,
           SUM(CASE WHEN d.TargetDistance BETWEEN 4.5 AND 7  THEN COALESCE(d.ScoreObtained,0) ELSE 0 END) AS pM,
           SUM(CASE WHEN d.TargetDistance BETWEEN 7.5 AND 10 THEN COALESCE(d.ScoreObtained,0) ELSE 0 END) AS pL,
           SUM(d.DeviatedRight)                                        AS dR,
           SUM(d.DeviatedLeft)                                         AS dL,
           SUM(d.TargetDistance BETWEEN 1.5 AND 4  AND d.DeviatedRight) AS sR,
           SUM(d.TargetDistance BETWEEN 1.5 AND 4  AND d.DeviatedLeft)  AS sL,
           SUM(d.TargetDistance BETWEEN 4.5 AND 7  AND d.DeviatedRight) AS mR,
           SUM(d.TargetDistance BETWEEN 4.5 AND 7  AND d.DeviatedLeft)  AS mL,
           SUM(d.TargetDistance BETWEEN 7.5 AND 10 AND d.DeviatedRight) AS lR,
           SUM(d.TargetDistance BETWEEN 7.5 AND 10 AND d.DeviatedLeft)  AS lL
    FROM EvaluationDetailDirection d
    GROUP BY d.AssessDirectionId, d.AthleteId
) a ON a.AssessDirectionId = s.AssessDirectionId AND a.AthleteId = s.AthleteId
SET s.EffectivenessPercentage       = ROUND(IF(a.n  > 0, a.pts * 100 / (a.n  * 5), 0), 2),
    s.AccuracyPercentage            = ROUND(IF(a.n  > 0, a.hits * 100 / a.n, 0), 2),
    s.EffectiveThrow                = a.hits,
    s.FailedThrow                   = a.n - a.hits,
    s.ShortThrow                    = a.hS,
    s.MediumThrow                   = a.hM,
    s.LongThrow                     = a.hL,
    s.ShortEffectivenessPercentage  = ROUND(IF(a.nS > 0, a.hS * 100 / a.nS, 0), 2),
    s.MediumEffectivenessPercentage = ROUND(IF(a.nM > 0, a.hM * 100 / a.nM, 0), 2),
    s.LongEffectivenessPercentage   = ROUND(IF(a.nL > 0, a.hL * 100 / a.nL, 0), 2),
    s.ShortThrowAccuracy            = a.pS,
    s.MediumThrowAccuracy           = a.pM,
    s.LongThrowAccuracy             = a.pL,
    s.ShortAccuracyPercentage       = ROUND(IF(a.nS > 0, a.pS * 100 / (a.nS * 5), 0), 2),
    s.MediumAccuracyPercentage      = ROUND(IF(a.nM > 0, a.pM * 100 / (a.nM * 5), 0), 2),
    s.LongAccuracyPercentage        = ROUND(IF(a.nL > 0, a.pL * 100 / (a.nL * 5), 0), 2),
    s.TotalDeviatedRight            = a.dR,
    s.TotalDeviatedLeft             = a.dL,
    s.DeviatedRightPercentage       = ROUND(IF(a.n > 0, a.dR * 100 / a.n, 0), 2),
    s.DeviatedLeftPercentage        = ROUND(IF(a.n > 0, a.dL * 100 / a.n, 0), 2),
    s.ShortDeviatedRight            = a.sR,
    s.ShortDeviatedLeft             = a.sL,
    s.MediumDeviatedRight           = a.mR,
    s.MediumDeviatedLeft            = a.mL,
    s.LongDeviatedRight             = a.lR,
    s.LongDeviatedLeft              = a.lL;

COMMIT;
