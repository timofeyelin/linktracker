\set ON_ERROR_STOP on

set synchronous_commit = off;

truncate table
    subscription_tags,
    tags,
    subscriptions,
    links,
    tg_chats,
    outbox_messages
restart identity cascade;

with params as (
    select
        (:chat_start)::bigint as chat_start,
        (:chat_count)::int as chat_count,
        (:links_per_chat)::int as links_per_chat
),
inserted_chats as (
    insert into tg_chats (chat_id, created_at)
    select p.chat_start + chat_index - 1, now()
    from params p
    cross join generate_series(1, (select chat_count from params)) as chat_index
    returning chat_id
),
inserted_links as (
    insert into links (url, source, last_checked_at, last_observed_update_at, created_at)
    select
        'https://github.com/load-test/repo-' || link_index,
        'github',
        now(),
        now(),
        now()
    from params p
    cross join generate_series(1, p.chat_count * p.links_per_chat) as link_index
    returning id
),
numbered_links as (
    select
        id,
        row_number() over (order by id) as rn
    from inserted_links
)
insert into subscriptions (chat_id, link_id, filters, created_at)
select
    p.chat_start + ((nl.rn - 1) / p.links_per_chat),
    nl.id,
    '{}',
    now()
from numbered_links nl
cross join params p;

analyze tg_chats;
analyze links;
analyze subscriptions;
analyze tags;
analyze subscription_tags;
analyze outbox_messages;

select
    (select count(*) from tg_chats) as chats,
    (select count(*) from links) as links,
    (select count(*) from subscriptions) as subscriptions;
