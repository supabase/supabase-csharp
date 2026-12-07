create function public.fail_with_received_traceparent()
    returns void
    language plpgsql
    stable
as
$$
begin
    raise exception 'received traceparent: %', coalesce(current_setting('request.headers', true)::json ->> 'traceparent', 'none');
end;
$$;

grant execute on function public.fail_with_received_traceparent() to anon, authenticated, service_role;
