# Orgill S2S VPN Monitor

Blazor Server (.NET 10) + PostgreSQL application that monitors Cisco FTD Site-to-Site VPN tunnels via the Cisco FMC REST API, displays live status/duration/interesting networks/VTI routes, and sends configurable email alerts via an internal SMTP relay.

## Secrets & Configuration (Ubuntu 22.04 Server)

Sensitive credentials **must never be committed to Git**. Create a `.env` file directly on your Ubuntu server from `.env.example`:

```bash
cp .env.example .env
chmod 600 .env
nano .env
```

Fill in:
- `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`
- `FMC_BASE_URL`, `FMC_USERNAME`, `FMC_PASSWORD`
- `SMTP_HOST`, `SMTP_PORT`, `SMTP_FROM_ADDRESS` (and optional `SMTP_USERNAME` / `SMTP_PASSWORD`)
- `APP_IMAGE` (set to `ghcr.io/<your-github-user>/<your-repo>:latest` once pushed to GitHub)

## Running with Docker Compose

```bash
docker compose up -d
```

The web UI will be available on `http://<server-ip>:8080`.

## Dependabot & Auto-Rebuild / Update Emails

1. Push this repo to GitHub.
2. `.github/dependabot.yml` checks weekly for `.NET` base image, NuGet package, and GitHub Actions updates.
3. When a PR merges to `main`, `.github/workflows/docker-publish.yml` builds and pushes the updated container image to GitHub Container Registry (`ghcr.io`), embedding the commit SHA (`BUILD_VERSION`) and commit message (`BUILD_CHANGES`).
4. `watchtower` in `compose.yaml` checks every 5 minutes for a newer image, pulls it, and restarts the `app` container.
5. On startup, the app compares `BUILD_VERSION` against PostgreSQL; when it changes, it emails all enabled contacts (`Notify on Container Updates`) via your internal SMTP relay with the version and change summary.
# Orgill-S2S-VPN-Monitor
