-- SPDX-FileCopyrightText: 2025-2026 Randy Northrup
-- SPDX-License-Identifier: MIT
CREATE TABLE arcade_runs (
  id TEXT PRIMARY KEY,player TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  kind TEXT NOT NULL CHECK(kind IN ('endless','weekly')), seed TEXT NOT NULL,week TEXT,started INTEGER NOT NULL,
  finished INTEGER,points INTEGER,words INTEGER,elapsed_ms INTEGER,clears INTEGER,review INTEGER NOT NULL DEFAULT 0,
  replay_hash TEXT
);
CREATE INDEX arcade_ranks ON arcade_runs(kind,week,review,points DESC,elapsed_ms,finished);
CREATE TABLE arcade_chunks (
  run TEXT NOT NULL REFERENCES arcade_runs(id) ON DELETE CASCADE, part INTEGER NOT NULL,
  content TEXT NOT NULL,digest TEXT NOT NULL,expires INTEGER NOT NULL,PRIMARY KEY(run,part)
);
CREATE INDEX arcade_chunk_expiry ON arcade_chunks(expires);
