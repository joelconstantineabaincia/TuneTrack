<img src="src/TuneTrack/wwwroot/brand/logo-mark.svg" alt="TuneTrack logo" width="48" height="48" />

# TuneTrack

TuneTrack is a .NET 10 Blazor Web App that analyzes public playlists (or pasted tracklists) from Spotify, Apple Music, and YouTube Music, scores playlist diversity across genres, artists, and release eras, and suggests tracks with 30-second audio previews, clipboard copy, and personal bookmarks.

- **Live demo:** https://tunetrack-j8wu.onrender.com/ *(Hosted on Render's free tier — the service sleeps after 15 minutes of inactivity, so the first request after idle sleep can take about a minute to wake up.)*

![TuneTrack analyzer idle state](docs/screenshots/screenshot-1440-idle.png)

![TuneTrack desktop analysis results](docs/screenshots/screenshot-1440-eclectic.png)

![TuneTrack mobile responsive results](docs/screenshots/screenshot-390-eclectic.png)

## Quick Start

**Prerequisites:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Node.js](https://nodejs.org/).

```bash
dotnet run --project src/TuneTrack
```

Open the local URL printed in the terminal and click one of the three sample playlists to try TuneTrack immediately — no account or database is required.

---

## Features

- **Link, sample & tracklist analysis (`/`)**: Paste a public playlist URL (validated inline for valid HTTP/HTTPS URLs and supported platforms), launch an offline sample playlist (*Eclectic Horizon*, *Strictly Synth-Pop*, or *Modern Alt & Indie Wave*), or paste `'Artist - Title'` lines when track metadata isn't exposed. Filter analyzed tracks live by search text or genre chips.
- **Diversity Scorecard**: Summarizes genre balance, artist variety, and era spread out of `100`, with coverage indicators (`Matched X of Y tracks`, `Based on X of Y tracks` under half coverage, `Not enough data` at zero matches, and `— Genres` when zero genres match).
- **Track suggestions (`/`, `/saved`)**: Suggests up to 8 new tracks (via iTunes Search, widening to adjacent genres when the score is under `40`) with 30-second audio previews, one-click `Title — Artist` copy, bookmark toggling to **Saved** (`/saved`), and editable personal notes (`maxlength 200`).
- **History (`/history`)**: Records completed analyses per browser, renders timestamps in the viewer's local timezone, and lets users rename saved analyses inline (`maxlength 100`) or delete them.

### How the Score Works

`DiversityScorer` computes a `0–100` weighted total from three sub-scores:

- **Genre Variety (40%)**: Normalized Shannon entropy over distinct genres on matched tracks (`min(matchedTracks, 8)` buckets; `0` when zero or one genre is present).
- **Artist Uniqueness (35%)**: Ratio of distinct normalized artist credits to total tracks (`distinctArtists / trackCount × 100`).
- **Era Spread (25%)**: Up to `60` points from distinct release decades (capped at `5` decades) plus up to `40` points from total release-year span (capped at `40` years).

---

## Why Blazor Interactive Server

TuneTrack runs on **Blazor Web App (Interactive Server)** so UI state changes over SignalR while all external HTTP requests and database access remain strictly on the server:

- **Credentials stay on the server**: The PostgreSQL connection string (`ConnectionStrings__DefaultConnection`) never leaves the backend host or enters browser JavaScript/WebAssembly bundles.
- **Cross-origin playlist fetching works without CORS failures**: Public pages on Spotify (`open.spotify.com/embed/...`), Apple Music (`music.apple.com`), YouTube (`youtube.com/playlist`), and Apple iTunes Search/Lookup endpoints reject direct browser `fetch` calls via CORS; performing those reads server-side via `HttpClient` avoids browser CORS blocks cleanly.

---

## CRUD Operations & Data Model

### Entity-Relationship Summary

TuneTrack stores three core entities in `AppDbContext` scoped by an anonymous per-browser `ClientId`:

1. **`AnalyzedPlaylists`** (`Id` PK, `ClientId` indexed, `SourceUrl`, `Platform`, `Title`, `CoverUrl`, diversity sub-scores, `TrackCount`, `TotalDuration`, `AnalyzedAt`).
2. **`AnalyzedTracks`** (`Id` PK, `PlaylistId` FK → `AnalyzedPlaylists.Id` with `ON DELETE CASCADE`, `Title`, `Artist`, `Album`, `Genre`, `ReleaseYear`, `DurationMs`, `ArtworkUrl`, `PreviewUrl`).
3. **`SavedRecommendations`** (`Id` PK, `ClientId` indexed, `Title`, `Artist`, `Genre`, `ArtworkUrl`, optional `SourcePlaylistId` referencing `AnalyzedPlaylists.Id`, `Note` nullable `varchar(200)`, `SavedAt`).

### CRUD Mapping

| Operation | Page / Feature | Service Method & Persistence |
|---|---|---|
| **Create** | Analyze a playlist URL, sample, or pasted tracklist (`/`); Bookmark a suggested track (`/`) | `AnalyzeUrlAsync` / `AnalyzeSampleAsync` / `AnalyzeManualTrackListAsync` insert `AnalyzedPlaylists` + `AnalyzedTracks`; `SaveRecommendationAsync` / `ToggleSavedRecommendationAsync` insert `SavedRecommendations`. |
| **Read** | Open past analyses (`/history`), reload a saved report (`/?id={id}`), view bookmarked tracks (`/saved`) | `GetHistoryAsync`, `GetPlaylistByIdAsync`, and `GetSavedRecommendationsAsync` query rows filtered by `ClientId`. |
| **Update** | Rename an analysis inline (`/history`); add or edit a personal note on a saved track (`/saved`) | `RenameHistoryItemAsync` updates `AnalyzedPlaylists.Title` (`<= 100` chars); `UpdateSavedNoteAsync` updates/clears `SavedRecommendations.Note` (`<= 200` chars), both scoped by `ClientId`. |
| **Delete** | Delete an analysis (`/history`); un-bookmark (`/`) or remove a saved track (`/saved`) | `DeleteHistoryItemAsync` removes the `AnalyzedPlaylists` row (cascading to `AnalyzedTracks`); `RemoveSavedRecommendationAsync` / `ToggleSavedRecommendationAsync` delete from `SavedRecommendations`. |

---

## Platform Support

| Platform | What Is Retrieved | Known Limits | Paste-Tracklist Fallback |
|---|---|---|---|
| **Spotify** | Reads public embed HTML (`open.spotify.com/embed/playlist/{id}` `__NEXT_DATA__`) for title, cover, track titles, artists, and durations, then enriches up to `100` tracks via iTunes Search (with a `country=PH` fallback pass). | Tracks absent from iTunes keep title/artist/duration without genre/year/album; unauthenticated embeds and iTunes calls remain subject to upstream rate limits (`429`/`403`). | Falls back to Spotify oEmbed title/cover + `'Artist - Title'` paste form if embed track data is unavailable. |
| **Apple Music** | Reads public `music.apple.com/{country}/playlist/...` HTML (`serialized-server-data`, falling back to `music:song` meta / JSON-LD IDs) for real titles, artists, albums, durations, and numeric track IDs, then resolves up to `100` tracks in batches of `50` via Apple's keyless `itunes.apple.com/lookup?id=...&country={storefront}` endpoint. | Requires a public `/playlist/` page with recoverable artist credits for the majority of tracks. Storefront is derived from the URL path. | Album (`/album/`), single-song (`/song/`), or majority-unknown-artist pages return the partial header/cover state with the paste form. |
| **YouTube Music** | Paste-only in typical use because YouTube Music playlists generally do not expose structured track lists publicly to unauthenticated requests. `YouTubeMusicPlaylistProvider` attempts a best-effort parse of `ytInitialData` via `youtube.com/playlist?list=...` (`- Topic` channels or `Artist - Title` video titles, up to `100` tracks enriched via iTunes Search) before falling back. | Region/consent gates, non-music uploads, or private/unlisted YouTube Music lists expose no structured tracks. | Returns the partial playlist header/cover and prompts to paste tracks (`Artist - Title`, one per line). |

---

## Run Locally

**Prerequisites:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Node.js](https://nodejs.org/) (building automatically runs `npm ci` if `node_modules` is missing and compiles Tailwind CSS via `npm run build:css`).

```bash
dotnet run --project src/TuneTrack
```

> **In-memory fallback mode:** If `ConnectionStrings:DefaultConnection` is missing, empty, contains placeholder credentials (`YOUR_PASSWORD`, `[PASSWORD]`, `changeme`, `<password>`), or fails to connect on startup, `Program.cs` falls back to **EF Core In-Memory** (`TuneTrackInMemory`) and logs a warning so the app still runs cleanly without Postgres (History and Saved reset on restart).

---

## Database Setup (Supabase PostgreSQL)

TuneTrack uses Entity Framework Core 10 with `Npgsql.EntityFrameworkCore.PostgreSQL`.

### 1. Get the Session Pooler Connection String

In your Supabase project dashboard:
1. Click **Connect** → **Direct** → **Session pooler** (IPv4-compatible pooler on port `5432`).
2. Format the connection string in `.NET` key-value syntax with `SSL Mode=Require;`:

```text
Host=aws-0-[region].pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.[project-ref];Password=[YOUR_PASSWORD];SSL Mode=Require;
```

### 2. Configure Locally via User Secrets

Store the connection string outside source control using `dotnet user-secrets`:

```bash
dotnet user-secrets init --project src/TuneTrack
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=aws-0-[region].pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.[project-ref];Password=your_actual_password;SSL Mode=Require;" --project src/TuneTrack
```

### 3. Apply Migrations

On startup, `Program.cs` calls `db.Database.Migrate()` automatically whenever a reachable PostgreSQL connection string is configured. You can also run migrations manually using the repo's local `dotnet-ef` manifest (`dotnet-tools.json`):

```bash
dotnet tool restore
dotnet ef database update --project src/TuneTrack --connection "Host=aws-0-[region].pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.[project-ref];Password=your_actual_password;SSL Mode=Require;"
```

> **Design-time factory note:** `src/TuneTrack/Data/AppDbContextFactory.cs` defaults to `localhost` for offline migration scaffolding, so pass `--connection` explicitly when updating Supabase via the CLI.

---

## Security Model

- **Server-side Npgsql connection only**: TuneTrack connects to PostgreSQL solely from the ASP.NET Core backend via Npgsql using the `ConnectionStrings__DefaultConnection` environment variable in production (or `dotnet user-secrets` in local development).
- **Row Level Security (RLS) lockdown**: RLS is enabled on all three Supabase tables (`AnalyzedPlaylists`, `AnalyzedTracks`, and `SavedRecommendations`) with **no public policies**, blocking the Supabase `anon` key from reading or writing any table through Supabase's PostgREST/Data API.
- **No committed secrets**: `.gitignore` and `.dockerignore` exclude `.env*`, local `bin`/`obj` outputs, and secrets; `appsettings.json` holds only a non-functional `[YOUR_PASSWORD]` template.

---

## Deployment

TuneTrack ships with a multi-stage [Dockerfile](Dockerfile) and [render.yaml](render.yaml) configured for a free **Render Web Service** (`runtime: docker`, `plan: free`).

- **Environment variables on Render**:
  - `ConnectionStrings__DefaultConnection` (`sync: false` in `render.yaml`) — set in the Render Dashboard to your Supabase Session pooler connection string (if omitted or unreachable, TuneTrack falls back cleanly to in-memory storage).
  - `PORT` — injected automatically by Render; `Program.cs` binds `0.0.0.0:$PORT` (defaulting to `8080`) behind `UseForwardedHeaders()` so Blazor Interactive Server SignalR circuits and HTTPS links work cleanly behind Render's TLS-terminating reverse proxy.
- **Health check**: Render probes `GET /healthz`, which returns HTTP `200` (`{"status":"ok"}`) without hitting external APIs or the database.
- **Free plan wake-up delay**: Render free Web Services spin down after 15 minutes of inactivity, so the first load after sleeping can take around a minute.

---

## Tests

Run the full xUnit suite (`tests/TuneTrack.Tests`):

```bash
dotnet test
```

What the `43` unit tests cover (using EF Core In-Memory and stubbed HTTP responses — no live network or database required):

- **`DiversityScorerTests`**: Weighted `40 / 35 / 25` scoring, empty/single-track safety, and handling missing genres or release years.
- **`FallbackTrackListParserTests`**: `'Artist - Title'` parsing across dashes (`-`, `–`, `—`), numbered lists (`1.`, `1)`), whitespace normalization, preserving numeric artist names (`50 Cent`), and `ParseWithValidation` flagging unparseable lines and URLs.
- **`TrackEnricherServiceTests`**: iTunes genre normalization, artist matching (featuring credits, hyphenated names like `Flow-G`, reordered collaborators, wrong-artist rejection), title cleaning, `429`/`403`/timeout backoff without negative-cache poisoning, `country=PH` fallback pass, and batch `/lookup` by ID with caching.
- **`PlaylistAndProviderTests`**: Spotify `__NEXT_DATA__`, YouTube `ytInitialData`, Apple Music trimmed HTML parsing (`serialized-server-data`, storefront ID resolution, meta-ID fallback, unknown-artist partial fallback, `/album/` & `/song/` partial handling), History exclusion guards, URL validation (`ValidatePlaylistUrl`), bookmark save/toggle/error logging, and `ClientId`-scoped Update CRUD (`RenameHistoryItemAsync`, `UpdateSavedNoteAsync`, ownership checks, length guards, and DB failure logging).
- **`RecommendationEngineTests`**: Deduplication, excluding existing tracks/artists, round-robin genre sampling, and adjacent-genre expansion when score `< 40`.
- **`SamplePlaylistServiceTests`**: Offline cover asset paths and derived metadata consistency.

---

## Project Structure

```text
TuneTrack.slnx
Dockerfile                     # Multi-stage .NET 10 SDK + Node.js build and ASP.NET runtime image
render.yaml                    # Render free-tier Docker Web Service blueprint (/healthz check)
dotnet-tools.json              # Local dotnet-ef tool manifest (v11.0.0)
package.json                   # Tailwind CSS, PostCSS, Autoprefixer, Sharp & Puppeteer-core devDependencies
tailwind.config.js
README.md
scripts/
  generate-brand-assets.js     # Dev-only script generating PNG favicons & 1200x630 OG card via sharp
  verify-ui.js                 # Automated Puppeteer-core UI check & screenshot runner
docs/
  design-system.md             # Typography, palette tokens, and layout guidelines
  plans/                       # Feature and fix implementation plans
  screenshots/                 # 1440px and 390px rendered UI captures
src/
  TuneTrack/
    Components/
      Layout/                  # MainLayout navigation shell & SignalR ReconnectModal
      Pages/                   # Home (/), History (/history), Saved (/saved), Error, NotFound
    Data/                      # AppDbContext & design-time AppDbContextFactory
    Migrations/                # EF Core PostgreSQL migrations (including AddSavedRecommendationNote)
    Models/                    # AnalyzedPlaylist, AnalyzedTrack, SavedRecommendation
    Services/
      Analysis/                # IDiversityScorer, DiversityScorer
      Providers/               # Spotify, Apple Music, YouTube Music providers, FallbackTrackListParser, PlaylistService
      Recommendations/         # IRecommendationEngine, RecommendationEngine, TrackEnricherService
      Samples/                 # ISamplePlaylistService, SamplePlaylistService
    Styles/                    # Tailwind CSS input (app.css)
    wwwroot/                   # Static images, JS interop (tunetrack.js), compiled css/app.css
    Program.cs
    TuneTrack.csproj
tests/
  TuneTrack.Tests/
    Fixtures/                  # Trimmed saved HTML test fixtures
    *Tests.cs                  # xUnit tests across analysis, providers, enrichment, CRUD & recommendations
```

---

## Known Limitations

- **Incomplete upstream metadata**: Not every track exists in Apple's iTunes Search / Lookup catalog; unmatched tracks are excluded from genre diversity and distribution calculations, and rapid uncached bursts can hit upstream rate limits.
- **Per-browser storage only**: There are no user accounts or sign-in; History and Saved bookmarks are isolated per browser via `localStorage` (`tunetrack_client_id`).
- **Public-link dependency**: Playlist fetching relies on unauthenticated public pages (`open.spotify.com/embed`, `music.apple.com`, `youtube.com/playlist`) whose markup can change upstream.

---

## Tech Stack

.NET 10 · Blazor Web App (Interactive Server) · Entity Framework Core 10 · Npgsql (PostgreSQL / Supabase + EF Core In-Memory fallback) · Tailwind CSS · xUnit · Puppeteer-core

*Built with an AI-assisted engineering workflow using implementation plans in `docs/plans/`, TDD unit checks, and automated Puppeteer-core browser verification.*
