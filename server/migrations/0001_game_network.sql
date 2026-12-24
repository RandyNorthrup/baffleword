-- SPDX-FileCopyrightText: 2025-2026 Randy Northrup
-- SPDX-License-Identifier: MIT
CREATE TABLE players (
  id TEXT PRIMARY KEY,
  handle TEXT NOT NULL,
  folded TEXT NOT NULL UNIQUE,
  skeleton TEXT NOT NULL UNIQUE,
  device_hash TEXT NOT NULL UNIQUE,
  created INTEGER NOT NULL,
  renamed INTEGER,
  consent TEXT NOT NULL,
  last_seen INTEGER NOT NULL,
  allow_friend_text INTEGER NOT NULL DEFAULT 0 CHECK(allow_friend_text IN (0,1))
);
CREATE TABLE held_handles (
  folded TEXT PRIMARY KEY,
  skeleton TEXT NOT NULL UNIQUE,
  until_ms INTEGER NOT NULL
);
CREATE TABLE sessions (
  id TEXT PRIMARY KEY,
  player TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  refresh_hash TEXT NOT NULL UNIQUE,
  expires INTEGER NOT NULL
);
CREATE INDEX sessions_player ON sessions(player);
CREATE TABLE rounds (
  id TEXT PRIMARY KEY,
  player TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  style TEXT NOT NULL CHECK(style IN ('daily','tournament','seeded')),
  size INTEGER NOT NULL CHECK(size IN (4,5,6)),
  seed TEXT NOT NULL,
  board_key TEXT NOT NULL,
  daily TEXT,
  started INTEGER NOT NULL,
  finished INTEGER,
  points INTEGER,
  word_count INTEGER,
  last_ms INTEGER,
  review INTEGER NOT NULL DEFAULT 0,
  submission_hash TEXT,
  unique(player,daily,size)
);
CREATE INDEX ranks ON rounds(style,size,board_key,review,points DESC,last_ms,finished);
CREATE INDEX player_history ON rounds(player,started);
CREATE TABLE round_replays (
  round_id TEXT PRIMARY KEY REFERENCES rounds(id) ON DELETE CASCADE,
  traces TEXT NOT NULL,
  expire_at INTEGER NOT NULL
);
CREATE TABLE contacts (
  first_id TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  second_id TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  requester TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  accepted INTEGER NOT NULL DEFAULT 0,
  created INTEGER NOT NULL,
  PRIMARY KEY(first_id,second_id),
  CHECK(first_id<second_id)
);
CREATE TABLE blocks (
  owner TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  target TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  PRIMARY KEY(owner,target), CHECK(owner<>target)
);
CREATE TABLE rate_limits (bucket TEXT PRIMARY KEY, hits INTEGER NOT NULL, until_ms INTEGER NOT NULL);
CREATE INDEX expired_limits ON rate_limits(until_ms);
CREATE TABLE reports (
  id TEXT PRIMARY KEY,
  reporter TEXT REFERENCES players(id) ON DELETE SET NULL,
  subject TEXT REFERENCES players(id) ON DELETE SET NULL,
  reason TEXT NOT NULL,
  evidence TEXT,
  created INTEGER NOT NULL
);
