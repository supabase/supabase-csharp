create function typegen.search_books(query text)
    returns setof typegen.books
    language sql
    stable as
$$
select *
from typegen.books
where books.title ilike '%' || query || '%'
order by books.id;
$$;

create function typegen.search_books(query text, max_length integer)
    returns setof typegen.books
    language sql
    stable as
$$
select *
from typegen.books
where books.title ilike '%' || query || '%'
  and length(books.title) <= max_length
order by books.id;
$$;

create function typegen.titles_of(author_id bigint)
    returns table (title text, published_on date)
    language sql
    stable as
$$
select books.title, books.published_on
from typegen.books
where books.author_id = titles_of.author_id
order by books.id;
$$;

create function typegen.count_books(author_id bigint, genre typegen.genre default null)
    returns bigint
    language sql
    stable as
$$
select count(*)
from typegen.books
where books.author_id = count_books.author_id
  and (count_books.genre is null or books.genre = count_books.genre);
$$;

create function typegen.book_ids(author_id bigint)
    returns setof bigint
    language sql
    stable as
$$
select books.id
from typegen.books
where books.author_id = book_ids.author_id
order by books.id;
$$;

create function typegen.rename_book(book_id bigint, title text)
    returns void
    language sql as
$$
update typegen.books
set title = rename_book.title
where books.id = rename_book.book_id;
$$;

create function typegen.first_book(author_id bigint)
    returns typegen.books
    language sql
    stable as
$$
select *
from typegen.books
where books.author_id = first_book.author_id
order by books.id
limit 1;
$$;

create function typegen.echo(jsonb)
    returns jsonb
    language sql
    immutable as
$$
select $1;
$$;

create function typegen.title_upper(typegen.books)
    returns text
    language sql
    stable as
$$
select upper($1.title);
$$;

create function typegen.author_name(author typegen.authors)
    returns text
    language sql
    stable as
$$
select author.name;
$$;

create function typegen.ambiguous(value integer)
    returns integer
    language sql
    immutable as
$$
select value;
$$;

create function typegen.ambiguous(value text)
    returns text
    language sql
    immutable as
$$
select value;
$$;

create function typegen.secrets_of(author_id bigint)
    returns setof auth.users
    language sql
    stable
    security definer as
$$
select *
from auth.users
where false;
$$;

grant execute on all functions in schema typegen to anon, authenticated, service_role;
