# syntax=docker/dockerfile:1
# Mistgate server image: SDK stage builds/publishes Mistgate.Server, runtime stage is aspnet:10.0 as a non-root user.
#
# Build context: this folder (server/, the git repo). The client protocol descriptors are in Mistgate.Protocol/proto.
# Not in the image: game data tables / navmesh (mounted read-only at run time), appsettings.local.json (mounted), the
# database, auth.secret, passwords (.dockerignore keeps them out of the build context).

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src/server

# restore first (cached until a project file changes)
COPY Directory.Build.props ./
COPY Mistgate.Protocol/Mistgate.Protocol.csproj Mistgate.Protocol/
COPY Mistgate.Config/Mistgate.Config.csproj Mistgate.Config/
COPY Mistgate.Domain/Mistgate.Domain.csproj Mistgate.Domain/
COPY Mistgate.GameData/Mistgate.GameData.csproj Mistgate.GameData/
COPY Mistgate.Persistence/Mistgate.Persistence.csproj Mistgate.Persistence/
COPY Mistgate.Persistence.Postgres/Mistgate.Persistence.Postgres.csproj Mistgate.Persistence.Postgres/
COPY Mistgate.Net/Mistgate.Net.csproj Mistgate.Net/
COPY Mistgate.Cluster/Mistgate.Cluster.csproj Mistgate.Cluster/
COPY Mistgate.Cluster.Redis/Mistgate.Cluster.Redis.csproj Mistgate.Cluster.Redis/
COPY Mistgate.Game/Mistgate.Game.csproj Mistgate.Game/
COPY Mistgate.Admin/Mistgate.Admin.csproj Mistgate.Admin/
COPY Mistgate.Updater/Mistgate.Updater.csproj Mistgate.Updater/
COPY Mistgate.Server/Mistgate.Server.csproj Mistgate.Server/
RUN dotnet restore Mistgate.Server/Mistgate.Server.csproj

COPY . .
RUN dotnet publish Mistgate.Server/Mistgate.Server.csproj -c Release -o /app --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
# mount points for the client-derived data (docker-compose.yml mounts them read-only)
RUN mkdir -p GameData/tables GameData/navmesh
# HttpPort, FrontPort, GatewayPort (Mistgate:* settings; keep the published ports equal to them: clients are told PublicHost:port)
EXPOSE 8080 7000 7100
# aspnet images ship the non-root user "app" (APP_UID 1654)
USER $APP_UID
ENTRYPOINT ["dotnet", "Mistgate.Server.dll"]
