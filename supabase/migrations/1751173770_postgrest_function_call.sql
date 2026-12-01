create function public.list_users_by_status(wanted_status public.user_status)
    returns setof public.users
    language sql
    stable as
$$
select *
from public.users
where users.status = wanted_status;
$$;

grant execute on function public.list_users_by_status(public.user_status) to anon, authenticated, service_role;
