# syntax=docker/dockerfile:1.29.0

FROM mcr.microsoft.com/dotnet/sdk:11.0.101@sha256:6a14ece77c00a311b43289dd63ba7ae5aec70242374648fb9c32e629a1434f7d AS build
WORKDIR /src

COPY src/ ./src/

# Project-level restore — the .dockerignore at repo root excludes src/Tests/
# which the solution file references, so `dotnet restore src/GhaylFleet.slnx`
# would fail inside the build context. Project-level restore pulls the same
# transitive graph for our purposes.
RUN dotnet restore src/Host/GhaylFleet.DbMigrator/GhaylFleet.DbMigrator.csproj
RUN dotnet publish src/Host/GhaylFleet.DbMigrator/GhaylFleet.DbMigrator.csproj \
    -c Release \
    --no-restore \
    -o /publish

# Same pinned Ubuntu base as the API. Require the USN-9730-1 fix on each build.
FROM mcr.microsoft.com/dotnet/aspnet:11.0.1-resolute@sha256:ec42ae2b180bd5ac1bb71d9aa746edacde13428a75ebc4d859917742a63edc30 AS runtime
RUN set -eu; \
    sed -i 's|http://archive.ubuntu.com|https://archive.ubuntu.com|g; s|http://security.ubuntu.com|https://security.ubuntu.com|g' /etc/apt/sources.list.d/ubuntu.sources; \
    apt-get -o Acquire::Retries=3 update; \
    DEBIAN_FRONTEND=noninteractive apt-get upgrade -y --no-install-recommends; \
    version="$(dpkg-query -W -f='${Version}' libc6)"; \
    dpkg --compare-versions "$version" ge 2.43-2ubuntu2.8; \
    echo "Migrator libc6 $version"; \
    rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /publish .

USER $APP_UID
# Migrator reads DOTNET_ENVIRONMENT to pick appsettings.<env>.json overrides.
ENV DOTNET_ENVIRONMENT=Production
ENTRYPOINT ["dotnet", "GhaylFleet.DbMigrator.dll"]
# Default command: apply migrations. Compose overrides with `command: ["apply"]`
# explicitly so it's grep-able in the compose file.
CMD ["apply"]
