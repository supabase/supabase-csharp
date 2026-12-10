create table public.shelf_items
(
    code  text primary key,
    name  text null,
    price text null
);

create table public.shelf_items_archive
(
    code  text primary key,
    name  text null,
    price text null
);

grant select, insert, update, delete on public.shelf_items, public.shelf_items_archive to anon, authenticated, service_role;

alter publication supabase_realtime add table public.shelf_items_archive;
alter table public.shelf_items_archive replica identity full;
