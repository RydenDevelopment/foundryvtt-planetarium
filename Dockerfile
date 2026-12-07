# FoundryVTT Planetarium container image.
# Build: docker build -t foundryvtt-planetarium .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so package downloads are cached between builds.
COPY Planetarium.slnx ./
COPY src/Planetarium.Core/Planetarium.Core.csproj src/Planetarium.Core/
COPY src/Planetarium.Data/Planetarium.Data.csproj src/Planetarium.Data/
COPY src/Planetarium.Web/Planetarium.Web.csproj src/Planetarium.Web/
RUN dotnet restore src/Planetarium.Web/Planetarium.Web.csproj

COPY src/ src/
RUN dotnet publish src/Planetarium.Web/Planetarium.Web.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# SQLite database and other state live here (mount a volume).
RUN mkdir -p /app/data && chown $APP_UID /app/data
VOLUME /app/data

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Planetarium.Web.dll"]
