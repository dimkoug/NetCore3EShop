# syntax=docker/dockerfile:1
# Runs every test. Built by docker-compose.yml: docker compose run --rm --build tests
FROM node:24-slim AS node

FROM mcr.microsoft.com/dotnet/sdk:11.0
WORKDIR /src
COPY --from=node /usr/local/bin/node /usr/local/bin/node

# Restore first, so that the packages are only downloaded again when a project file changes.
COPY global.json Directory.Build.props Directory.Packages.props dotnet-tools.json ShopProject.slnx ./
COPY --parents ShopProject.*/*.csproj tests/Directory.Build.props tests/*/*.csproj ./
RUN dotnet restore ShopProject.slnx && dotnet tool restore

COPY . .
RUN dotnet build ShopProject.slnx --no-restore

CMD ["bash", "tests/run.sh"]
