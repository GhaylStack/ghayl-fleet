# syntax=docker/dockerfile:1.29.0

# ── Build stage ─────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:11.0.101@sha256:6a14ece77c00a311b43289dd63ba7ae5aec70242374648fb9c32e629a1434f7d AS build
WORKDIR /src

# Copy the entire src/ tree so dotnet restore + publish have everything
# they need (Directory.Build.props / Directory.Packages.props / global.json
# centralize versions, so we can't easily prune to just one project).
# Note: src/Tests/ is excluded via .dockerignore — restore targets the API
# project directly (not the solution) to avoid referencing missing test projects.
COPY src/ ./src/

RUN dotnet restore src/Host/GhaylFleet.Api/GhaylFleet.Api.csproj
RUN dotnet publish src/Host/GhaylFleet.Api/GhaylFleet.Api.csproj \
    -c Release \
    --no-restore \
    -p:PlaywrightPlatform=linux \
    -o /publish

# ── Runtime stage ──────────────────────────────────────────────────
# Chromium prints reports and invoices under the non-root API identity.
FROM mcr.microsoft.com/dotnet/aspnet:11.0.1-resolute@sha256:ec42ae2b180bd5ac1bb71d9aa746edacde13428a75ebc4d859917742a63edc30 AS runtime
ENV PLAYWRIGHT_BROWSERS_PATH=/ms-playwright
WORKDIR /app
# The bundled Node executable needs libatomic before it can install Chromium dependencies.
RUN --mount=type=bind,from=build,source=/publish/.playwright,target=/app/.playwright \
    set -eu; case "$(dpkg --print-architecture)" in amd64) nodearch=linux-x64;; arm64) nodearch=linux-arm64;; *) exit 1;; esac; \
    sed -i 's|http://archive.ubuntu.com|https://archive.ubuntu.com|g; s|http://security.ubuntu.com|https://security.ubuntu.com|g' /etc/apt/sources.list.d/ubuntu.sources; \
    printf 'Acquire::Retries "3";\nAcquire::https::Timeout "45";\n' > /etc/apt/apt.conf.d/80-ghayl-build; \
    apt-get update; \
    apt-get upgrade -y --no-install-recommends; \
    apt-get install -y --no-install-recommends libatomic1; \
    ".playwright/node/$nodearch/node" .playwright/package/cli.js install --with-deps chromium; \
    chmod -R a+rX "$PLAYWRIGHT_BROWSERS_PATH"; \
    rm -rf /var/lib/apt/lists/* /etc/apt/apt.conf.d/80-ghayl-build
COPY --from=build /publish .
# NuGet may publish its Linux driver with owner-only execute permission.
RUN chmod 0555 /app/.playwright/node/linux-*/node

USER $APP_UID
RUN set -eu; case "$(dpkg --print-architecture)" in amd64) nodearch=linux-x64;; arm64) nodearch=linux-arm64;; *) exit 1;; esac; \
    "/app/.playwright/node/$nodearch/node" --version
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_ENVIRONMENT=Production
EXPOSE 8080
ENTRYPOINT ["dotnet", "GhaylFleet.Api.dll"]
