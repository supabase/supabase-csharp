create function public.usernames_with_status(wanted_status public.user_status)
    returns setof text
    language sql
    stable as
$$
select username
from public.users
where users.status = wanted_status
order by username;
$$;

create function public.count_users_with_status(wanted_status public.user_status default null)
    returns bigint
    language sql
    stable as
$$
select count(*)
from public.users
where wanted_status is null
   or users.status = wanted_status;
$$;

create function public.require_positive(value integer)
    returns void
    language plpgsql
    immutable as
$$
begin
    if value <= 0 then
        raise exception 'value must be positive' using errcode = '22023';
    end if;
end;
$$;

create function personal.count_users()
    returns bigint
    language sql
    stable as
$$
select count(*)
from personal.users;
$$;

grant execute on function public.usernames_with_status(public.user_status) to anon, authenticated, service_role;
grant execute on function public.count_users_with_status(public.user_status) to anon, authenticated, service_role;
grant execute on function public.require_positive(integer) to anon, authenticated, service_role;
grant execute on function personal.count_users() to anon, authenticated, service_role;
