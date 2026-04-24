--liquibase formatted sql

--changeset author:transactional-outbox splitStatements:true

create table outbox_messages
(
    id           uuid primary key,
    event_type   text        not null,
    payload      jsonb       not null,
    created_at   timestamptz not null default now(),
    processed_at timestamptz,
    error_text   text
);

create index ix_outbox_unprocessed on outbox_messages (created_at)
    where processed_at is null and error_text is null;