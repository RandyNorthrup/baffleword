-- SPDX-FileCopyrightText: 2025-2026 Randy Northrup
-- SPDX-License-Identifier: MIT
CREATE TABLE ratings (
  player TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  size INTEGER NOT NULL, value REAL NOT NULL, deviation REAL NOT NULL, volatility REAL NOT NULL,
  played INTEGER NOT NULL, PRIMARY KEY(player,size)
);
CREATE TABLE queue (
  player TEXT PRIMARY KEY REFERENCES players(id) ON DELETE CASCADE,
  size INTEGER NOT NULL, format TEXT NOT NULL CHECK(format IN ('race','claim')), joined INTEGER NOT NULL
);
CREATE TABLE matches (
  id TEXT PRIMARY KEY, size INTEGER NOT NULL, format TEXT NOT NULL CHECK(format IN ('race','claim')),
  a TEXT REFERENCES players(id) ON DELETE SET NULL, b TEXT REFERENCES players(id) ON DELETE SET NULL,
  seed TEXT NOT NULL, opens INTEGER NOT NULL, ends INTEGER NOT NULL, forfeit TEXT, settlement TEXT
);
CREATE INDEX matches_a ON matches(a,settlement);
CREATE INDEX matches_b ON matches(b,settlement);
CREATE TABLE match_words (
  match_id TEXT NOT NULL REFERENCES matches(id) ON DELETE CASCADE,
  player TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE, word TEXT NOT NULL, claimed TEXT,
  points INTEGER NOT NULL, at_ms INTEGER NOT NULL, PRIMARY KEY(match_id,player,word), UNIQUE(match_id,claimed)
);
CREATE TABLE messages (
  id TEXT PRIMARY KEY, sender TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  recipient TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE, match_id TEXT REFERENCES matches(id) ON DELETE CASCADE,
  phrase TEXT, content TEXT, state TEXT NOT NULL CHECK(state IN ('visible','pending','rejected')), sent INTEGER NOT NULL
);
CREATE INDEX conversation ON messages(sender,recipient,sent);
CREATE TABLE events (
  id TEXT PRIMARY KEY, name TEXT NOT NULL, opens INTEGER NOT NULL, closes INTEGER NOT NULL,
  size INTEGER NOT NULL, seed1 TEXT NOT NULL, seed2 TEXT NOT NULL, seed3 TEXT NOT NULL
);
ALTER TABLE rounds ADD COLUMN event TEXT REFERENCES events(id) ON DELETE CASCADE;
ALTER TABLE rounds ADD COLUMN stage INTEGER;
CREATE UNIQUE INDEX one_event_attempt ON rounds(player,event,stage) WHERE event IS NOT NULL;
