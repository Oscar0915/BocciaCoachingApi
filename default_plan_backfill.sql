-- Asigna el plan por defecto (Free) a los usuarios que hoy no tienen una suscripción activa.
-- Desde ahora los usuarios nuevos lo reciben al registrarse (Repositories/Subscriptions/DefaultPlanAssigner.cs).
-- Es idempotente: se puede ejecutar varias veces.
INSERT INTO `Subscription`
  (SubscriptionId, UserId, SubscriptionTypeId, Status, StartDate, IsTrial, IsAnnual, Currency, Notes, CreatedAt)
SELECT UUID(), u.UserId, st.SubscriptionTypeId, 'active', UTC_TIMESTAMP(), 0, 0, 'USD',
       'Plan por defecto asignado al registrarse.', UTC_TIMESTAMP()
FROM `User` u
CROSS JOIN (SELECT SubscriptionTypeId FROM `SubscriptionType` WHERE IsDefault = 1 AND IsActive = 1 LIMIT 1) st
WHERE NOT EXISTS (
  SELECT 1 FROM `Subscription` s WHERE s.UserId = u.UserId AND s.Status = 'active'
);
