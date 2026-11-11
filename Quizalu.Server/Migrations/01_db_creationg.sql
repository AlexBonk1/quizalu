
DO $$ 
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_type WHERE typname = 'review_status') THEN
        CREATE TYPE review_status AS ENUM ('review', 'approved', 'rejected');
    END IF;
END $$;

CREATE TABLE IF NOT EXISTS users (
    id UUID PRIMARY KEY DEFAULT uuidv7(), 
    username VARCHAR(80) NOT NULL UNIQUE,
    password_hash VARCHAR(255), 
    avatar TEXT,
    total_score INT NOT NULL DEFAULT 0 check (total_score >= 0)
);

CREATE TABLE IF NOT EXISTS categories (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    name VARCHAR(80) NOT NULL UNIQUE,
    icon_name VARCHAR(50),
    is_active BOOLEAN NOT NULL DEFAULT TRUE
);


CREATE TABLE IF NOT EXISTS questions (
    id UUID PRIMARY KEY DEFAULT uuidv7(),
    category_id UUID NOT NULL REFERENCES categories(id) ON DELETE RESTRICT,
    difficulty SMALLINT NOT NULL CHECK (difficulty >= 1 AND difficulty <= 10),
    body TEXT NOT NULL,
    main_answer VARCHAR(255) NOT NULL,
    status review_status NOT NULL DEFAULT 'review',
    author_id UUID REFERENCES users(id) ON DELETE SET NULL
);

CREATE TABLE IF NOT EXISTS question_votes (
    user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    question_id UUID NOT NULL REFERENCES questions(id) ON DELETE CASCADE,
    vote_value INT NOT NULL CHECK (vote_value IN (1, -1)),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (user_id, question_id)
);

CREATE TABLE IF NOT EXISTS matches (
    id UUID PRIMARY KEY DEFAULT uuidv7(),
    played_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    players_count INT NOT NULL CHECK (players_count > 0),
    winner_id UUID REFERENCES users(id) ON DELETE SET NULL
);


CREATE TABLE IF NOT EXISTS match_results (
    match_id UUID NOT NULL REFERENCES matches(id) ON DELETE CASCADE,
    user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    score INT NOT NULL DEFAULT 0 check (score >=0),
    rank INT NOT NULL CHECK (rank > 0),
    PRIMARY KEY (match_id, user_id) 
);