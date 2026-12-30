-- Rookie's tables. Needs PostgreSQL 18 for uuidv7(). Safe to run again.

CREATE TABLE IF NOT EXISTS rookie_chat_sessions (
    id          uuid        PRIMARY KEY DEFAULT uuidv7(),
    title       text        NOT NULL DEFAULT 'New Chat',
    created_at  timestamptz NOT NULL DEFAULT now(),
    updated_at  timestamptz NOT NULL DEFAULT now(),
    is_archived boolean     NOT NULL DEFAULT false
);

CREATE TABLE IF NOT EXISTS rookie_chat_messages (
    id            uuid        PRIMARY KEY DEFAULT uuidv7(),
    session_id    uuid        NOT NULL REFERENCES rookie_chat_sessions (id) ON DELETE CASCADE,
    kind          text        NOT NULL DEFAULT 'text' CHECK (kind IN ('text', 'tool_call', 'tool_result', 'error')),
    role          text        NOT NULL CHECK (role IN ('user', 'assistant', 'system', 'tool')),
    content       text        NOT NULL,
    private       boolean     NOT NULL,
    input_tokens  integer,
    output_tokens integer,
    model         text,
    metadata      jsonb,
    created_at    timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS rookie_chat_messages_session_id
    ON rookie_chat_messages (session_id, created_at);

CREATE TABLE IF NOT EXISTS rookie_memories (
    id                uuid        PRIMARY KEY DEFAULT uuidv7(),
    content           text        NOT NULL,
    private           boolean     NOT NULL,
    source_message_id uuid        REFERENCES rookie_chat_messages (id) ON DELETE SET NULL,
    created_at        timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE IF NOT EXISTS rookie_settings (
    name  text PRIMARY KEY,
    value text NOT NULL
);
