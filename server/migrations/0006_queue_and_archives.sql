-- SPDX-FileCopyrightText: 2025-2026 Randy Northrup
-- SPDX-License-Identifier: MIT
ALTER TABLE queue ADD COLUMN seen INTEGER NOT NULL DEFAULT 0;
UPDATE queue SET seen=joined;
CREATE TABLE replay_objects (
  object_key TEXT PRIMARY KEY,player TEXT NOT NULL,expires INTEGER NOT NULL
);
CREATE INDEX replay_expiry ON replay_objects(expires);
CREATE TRIGGER expire_player_archives BEFORE DELETE ON players BEGIN UPDATE replay_objects SET expires=0 WHERE player=OLD.id; END;
