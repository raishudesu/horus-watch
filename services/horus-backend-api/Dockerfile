# Build context: repository root (needs shared BuildingBlocks and central package versions).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY services/shared/Horus.BuildingBlocks/Horus.BuildingBlocks.csproj services/shared/Horus.BuildingBlocks/
COPY services/horus-backend-api/src/Horus.BackendApi/Horus.BackendApi.csproj services/horus-backend-api/src/Horus.BackendApi/
RUN dotnet restore services/horus-backend-api/src/Horus.BackendApi
COPY services/shared/ services/shared/
COPY services/horus-backend-api/src/ services/horus-backend-api/src/
RUN dotnet publish services/horus-backend-api/src/Horus.BackendApi -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# curl for container health checks only.
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Horus.BackendApi.dll"]
