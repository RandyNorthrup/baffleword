-- SPDX-FileCopyrightText: 2025-2026 Randy Northrup
-- SPDX-License-Identifier: MIT
CREATE TABLE devices (
  proof_hash TEXT PRIMARY KEY, player TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE, created INTEGER NOT NULL
);
CREATE TABLE steam_links (steam_id TEXT PRIMARY KEY,player TEXT NOT NULL UNIQUE REFERENCES players(id) ON DELETE CASCADE,linked INTEGER NOT NULL);
CREATE TABLE recovery_emails (email_key TEXT PRIMARY KEY,player TEXT NOT NULL UNIQUE REFERENCES players(id) ON DELETE CASCADE);
CREATE TABLE email_tokens (
  token_hash TEXT PRIMARY KEY, purpose TEXT NOT NULL CHECK(purpose IN ('verify','recover')),
  player TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,email_key TEXT NOT NULL,expires INTEGER NOT NULL,consumed TEXT
);
CREATE INDEX email_expiry ON email_tokens(expires);
CREATE TABLE ranks_revision (id INTEGER PRIMARY KEY CHECK(id=1), version INTEGER NOT NULL);
INSERT INTO ranks_revision VALUES(1,1);
CREATE TRIGGER rank_on_score AFTER UPDATE OF finished,review ON rounds BEGIN UPDATE ranks_revision SET version=version+1; END;
CREATE TRIGGER rank_on_delete AFTER DELETE ON rounds WHEN OLD.finished IS NOT NULL BEGIN UPDATE ranks_revision SET version=version+1; END;
CREATE TRIGGER rank_on_handle AFTER UPDATE OF handle ON players BEGIN UPDATE ranks_revision SET version=version+1; END;
