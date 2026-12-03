alter publication supabase_realtime add table personal.users;
alter table personal.users replica identity full;
