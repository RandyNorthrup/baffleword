-- SPDX-FileCopyrightText: 2025-2026 Randy Northrup
-- SPDX-License-Identifier: MIT
CREATE TABLE steam_jobs (
  round_id TEXT PRIMARY KEY REFERENCES rounds(id) ON DELETE CASCADE, attempts INTEGER NOT NULL DEFAULT 0, next_try INTEGER NOT NULL DEFAULT 0
);
CREATE TRIGGER steam_verified_score AFTER UPDATE OF finished,review ON rounds
WHEN NEW.finished IS NOT NULL AND NEW.review=0 AND NEW.event IS NULL AND NEW.style IN ('daily','tournament')
AND EXISTS(SELECT 1 FROM steam_links WHERE player=NEW.player)
BEGIN INSERT OR IGNORE INTO steam_jobs(round_id) VALUES(NEW.id); END;
CREATE TRIGGER new_steam_link AFTER INSERT ON steam_links BEGIN
  INSERT OR IGNORE INTO steam_jobs(round_id) SELECT id FROM rounds WHERE player=NEW.player AND finished IS NOT NULL AND review=0
  AND event IS NULL AND style IN ('daily','tournament');
END;
CREATE TRIGGER arcade_rank_on_score AFTER UPDATE OF finished,review ON arcade_runs BEGIN UPDATE ranks_revision SET version=version+1; END;
CREATE TRIGGER arcade_rank_on_delete AFTER DELETE ON arcade_runs WHEN OLD.finished IS NOT NULL BEGIN UPDATE ranks_revision SET version=version+1; END;
