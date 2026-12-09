-- PostgreSQL initial schema
create extension if not exists pgcrypto;

create table if not exists workspaces (
  id uuid primary key default gen_random_uuid(),
  name text not null,
  created_at timestamptz not null default now()
);

create table if not exists app_users (
  id uuid primary key default gen_random_uuid(),
  email text unique not null,
  display_name text not null,
  created_at timestamptz not null default now()
);

create table if not exists workspace_members (
  workspace_id uuid references workspaces(id),
  user_id uuid references app_users(id),
  role text not null default 'owner',
  primary key(workspace_id, user_id)
);

create table if not exists currencies (
  id uuid primary key default gen_random_uuid(),
  workspace_id uuid not null references workspaces(id),
  code varchar(8) not null,
  name text not null,
  decimal_places smallint not null default 2,
  is_base boolean not null default false,
  unique(workspace_id, code)
);

create table if not exists cashboxes (
  id uuid primary key,
  workspace_id uuid not null references workspaces(id),
  name text not null,
  currency_id uuid not null references currencies(id),
  is_active boolean not null default true,
  updated_at timestamptz not null default now(),
  deleted_at timestamptz
);

create table if not exists categories (
  id uuid primary key,
  workspace_id uuid not null references workspaces(id),
  name text not null,
  kind text not null check (kind in ('income','expense')),
  updated_at timestamptz not null default now(),
  deleted_at timestamptz
);

create table if not exists transactions (
  id uuid primary key,
  workspace_id uuid not null references workspaces(id),
  cashbox_id uuid not null references cashboxes(id),
  category_id uuid references categories(id),
  kind text not null check (kind in ('income','expense','transfer_in','transfer_out')),
  amount numeric(20,4) not null check (amount > 0),
  currency_code varchar(8) not null,
  description text,
  occurred_at timestamptz not null,
  transfer_group_id uuid,
  device_id text not null,
  updated_at timestamptz not null default now(),
  deleted_at timestamptz
);

create index if not exists ix_transactions_workspace_date
  on transactions(workspace_id, occurred_at desc);
create index if not exists ix_transactions_updated
  on transactions(workspace_id, updated_at);
