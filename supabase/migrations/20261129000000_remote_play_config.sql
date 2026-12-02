create table if not exists public.remote_play_profiles (
  user_id uuid primary key references auth.users(id) on delete cascade,
  display_name text,
  controller_overlay jsonb not null default '{}'::jsonb,
  updated_at timestamptz not null default timezone('utc', now())
);

alter table public.remote_play_profiles enable row level security;

create policy "Users can read own remote play profile"
  on public.remote_play_profiles for select
  using (auth.uid() = user_id);

create policy "Users can insert own remote play profile"
  on public.remote_play_profiles for insert
  with check (auth.uid() = user_id);

create policy "Users can update own remote play profile"
  on public.remote_play_profiles for update
  using (auth.uid() = user_id)
  with check (auth.uid() = user_id);
