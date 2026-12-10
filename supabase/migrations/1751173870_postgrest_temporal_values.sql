create table public.temporal_values
(
    id                uuid primary key default gen_random_uuid(),
    label             text not null,
    timestamp_value   timestamp null,
    timestamptz_value timestamptz null,
    date_value        date null,
    time_value        time null,
    timetz_value      timetz null
);

grant select, insert, update, delete on table public.temporal_values to anon, authenticated, service_role;
