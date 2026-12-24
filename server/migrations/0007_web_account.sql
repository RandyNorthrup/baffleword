-- SPDX-FileCopyrightText: 2025-2026 Randy Northrup
-- SPDX-License-Identifier: MIT
CREATE TABLE web_codes (
  proof TEXT PRIMARY KEY,player TEXT NOT NULL REFERENCES players(id) ON DELETE CASCADE,expires INTEGER NOT NULL
);
CREATE INDEX web_code_expiry ON web_codes(expires);
