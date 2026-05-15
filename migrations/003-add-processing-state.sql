--liquibase formatted sql

--changeset author:processing-state splitStatements:true

alter table outbox_messages
    add column if not exists attempts integer not null default 0,
    add column if not exists locked_until timestamptz,
    add column if not exists failed_at timestamptz;

alter table links
    add column if not exists check_reserved_until timestamptz;

create index if not exists ix_links_check_reserved_until
    on links (check_reserved_until)
    where check_reserved_until is not null;

drop index if exists ix_outbox_unprocessed;

create index if not exists ix_outbox_unprocessed
    on outbox_messages (created_at)
    where processed_at is null and failed_at is null;
