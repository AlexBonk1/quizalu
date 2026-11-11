alter table users add column email VARCHAR(255) ON CONFLICT DO NOTHING;

alter table users drop column total_score ON CONFLICT DO NOTHING;