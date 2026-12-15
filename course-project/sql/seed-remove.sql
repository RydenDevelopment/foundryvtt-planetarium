-- Removes the course demo data loaded by seed.sql, and nothing else: exact id ranges, 'demo/' secrets and
-- the demo.loaded marker. Real rows created while the demo was loaded get higher ids, so they stay.
-- Children first; a real row that points at a demo row (e.g. a real system given a demo licence) stops it.

DELETE FROM event_deliveries WHERE event_id BETWEEN 1001 AND 1012;
DELETE FROM events WHERE id BETWEEN 1001 AND 1012;
DELETE FROM backup_copies WHERE backup_id BETWEEN 1001 AND 1077;
DELETE FROM backups WHERE id BETWEEN 1001 AND 1077;
DELETE FROM backup_schedule_destinations WHERE schedule_id BETWEEN 1001 AND 1006;
DELETE FROM backup_schedules WHERE id BETWEEN 1001 AND 1006;
DELETE FROM jobs WHERE id BETWEEN 1001 AND 1082;
UPDATE instances SET launch_world_id = NULL WHERE id BETWEEN 1001 AND 1006;
DELETE FROM worlds WHERE id BETWEEN 1001 AND 1011;
DELETE FROM instances WHERE id BETWEEN 1001 AND 1006;
DELETE FROM licences WHERE id BETWEEN 1001 AND 1002;
DELETE FROM backup_destinations WHERE id BETWEEN 1001 AND 1002;
DELETE FROM notification_targets WHERE id BETWEEN 1001 AND 1002;
DELETE FROM secrets WHERE name LIKE 'demo/%';
DELETE FROM settings WHERE name = 'demo.loaded';
