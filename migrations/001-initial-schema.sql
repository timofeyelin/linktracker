--liquibase formatted sql

--changeset author:initial-schema splitStatements:true

create table tg_chats
(
    chat_id    bigint primary key,
    created_at timestamptz not null default now()
);

create table links
(
    id                      bigserial primary key,
    url                     text        not null unique check (length(trim(url)) > 0),
    source                  text        not null check (source in ('github', 'stackoverflow', 'other')),
    last_checked_at         timestamptz,
    last_observed_update_at timestamptz not null default now(),
    created_at              timestamptz not null default now()
);

create index ix_links_last_checked on links (last_checked_at nulls first);

create table subscriptions
(
    id         bigserial primary key,
    chat_id    bigint      not null references tg_chats (chat_id) on delete cascade,
    link_id    bigint      not null references links (id) on delete cascade,
    filters    text[]      not null default '{}',
    created_at timestamptz not null default now(),

    unique (chat_id, link_id),
    unique (id, chat_id)
);

create index ix_subscriptions_link_id on subscriptions (link_id);

create table tags
(
    id         bigserial primary key,
    chat_id    bigint      not null references tg_chats (chat_id) on delete cascade,
    name       text        not null check (length(trim(name)) > 0),
    created_at timestamptz not null default now(),

    unique (id, chat_id)
);

create unique index ix_tags_chat_name_lower on tags (chat_id, lower(name));

create table subscription_tags
(
    subscription_id bigint not null,
    tag_id          bigint not null,
    chat_id         bigint not null,

    primary key (subscription_id, tag_id),

    foreign key (subscription_id, chat_id)
        references subscriptions (id, chat_id) on delete cascade,

    foreign key (tag_id, chat_id)
        references tags (id, chat_id) on delete cascade
);

create index ix_subscription_tags_tag_id on subscription_tags (tag_id);
CREATE INDEX ix_subscription_tags_subscription_id ON subscription_tags (subscription_id);