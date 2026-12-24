-- SPDX-FileCopyrightText: 2025-2026 Randy Northrup
-- SPDX-License-Identifier: MIT
-- A replayed refresh token closes the session it belonged to.
ALTER TABLE sessions ADD COLUMN previous_hash TEXT;
CREATE INDEX sessions_previous ON sessions(previous_hash);
-- A moderator can suspend a profile; its scores leave the public tables until it is restored.
ALTER TABLE players ADD COLUMN suspended INTEGER;
-- A match is rated only when both players opened its board.
ALTER TABLE matches ADD COLUMN a_seen INTEGER;
ALTER TABLE matches ADD COLUMN b_seen INTEGER;
