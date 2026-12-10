create table public.delivery_zones
(
    id         uuid primary key default gen_random_uuid(),
    label      text   not null,
    area       circle not null,
    open_hours tsrange null
);

grant select, insert, update, delete on table public.delivery_zones to anon, authenticated, service_role;
