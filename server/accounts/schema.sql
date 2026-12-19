PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS cover_objects (
 id TEXT PRIMARY KEY, owner TEXT NOT NULL, mime TEXT NOT NULL, ext TEXT NOT NULL,
 size INTEGER NOT NULL, expires_at INTEGER NOT NULL
);
CREATE TABLE IF NOT EXISTS cover_chunks (
 id TEXT NOT NULL REFERENCES cover_objects(id) ON DELETE CASCADE,
 part INTEGER NOT NULL, data TEXT NOT NULL, PRIMARY KEY(id,part)
);
CREATE INDEX IF NOT EXISTS covers_expiry ON cover_objects(expires_at);

CREATE TABLE IF NOT EXISTS cover_upload_limits (
 bucket TEXT PRIMARY KEY, count INTEGER NOT NULL, expires_at INTEGER NOT NULL
);
CREATE INDEX IF NOT EXISTS cover_upload_limits_expiry ON cover_upload_limits(expires_at);

CREATE TABLE IF NOT EXISTS accounts (
  discord_id TEXT PRIMARY KEY,
  username TEXT NOT NULL,
  avatar TEXT,
  updated_at INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS login_flows (
  id TEXT PRIMARY KEY,
  poll_hash TEXT,
  challenge TEXT,
  state_hash TEXT,
  discord_verifier TEXT,
  discord_id TEXT REFERENCES accounts(discord_id),
  expires_at INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS sessions (
  token_hash TEXT PRIMARY KEY,
  flow_id TEXT NOT NULL UNIQUE,
  discord_id TEXT NOT NULL REFERENCES accounts(discord_id),
  expires_at INTEGER NOT NULL
);

CREATE INDEX IF NOT EXISTS sessions_expiry ON sessions(expires_at);
CREATE INDEX IF NOT EXISTS login_flows_expiry ON login_flows(expires_at);

CREATE TABLE IF NOT EXISTS discord_profiles (
  discord_id TEXT PRIMARY KEY REFERENCES accounts(discord_id),
  global_name TEXT,
  banner TEXT,
  accent_color INTEGER
);

CREATE TABLE IF NOT EXISTS discord_cosmetics (
  discord_id TEXT PRIMARY KEY REFERENCES accounts(discord_id),
  data_json TEXT NOT NULL
);
