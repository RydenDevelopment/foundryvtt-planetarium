# FoundryVTT Planetarium container image.
# Build: docker build -t foundryvtt-planetarium .
# Multi-platform: docker buildx build --platform linux/amd64,linux/arm64 .

# The SDK stage runs on the build machine and cross-compiles for the target
# platform, so arm64 images don't need .NET to run under emulation.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
# Set by the release workflow from the git tag (e.g. 0.1.0).
ARG VERSION=0.0.0-dev
WORKDIR /src

# Restore first so package downloads are cached between builds.
COPY Planetarium.slnx ./
COPY src/Planetarium.Core/Planetarium.Core.csproj src/Planetarium.Core/
COPY src/Planetarium.Data/Planetarium.Data.csproj src/Planetarium.Data/
COPY src/Planetarium.Docker/Planetarium.Docker.csproj src/Planetarium.Docker/
COPY src/Planetarium.Web/Planetarium.Web.csproj src/Planetarium.Web/
RUN dotnet restore src/Planetarium.Web/Planetarium.Web.csproj -a $TARGETARCH

COPY src/ src/
# Course demo data (temporary): embedded into Planetarium.Data.
COPY course-project/sql/seed.sql course-project/sql/seed-remove.sql course-project/sql/
RUN dotnet publish src/Planetarium.Web/Planetarium.Web.csproj -c Release -a $TARGETARCH \
    --no-restore --self-contained false -p:Version=$VERSION -o /app/publish
# Empty data folder, copied into the runtime stage with the right owner (no RUN there,
# so arm64 images build without emulation).
RUN mkdir -p /app/data

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# SQLite database and other state live here (mount a volume).
# 1654 is the non-root app user of the .NET images ($APP_UID).
COPY --from=build --chown=1654:1654 /app/data /app/data
VOLUME /app/data

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Planetarium.Web.dll"]
