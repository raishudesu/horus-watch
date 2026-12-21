# Build context: repository root (needs shared BuildingBlocks and central package versions).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY services/shared/Horus.BuildingBlocks/Horus.BuildingBlocks.csproj services/shared/Horus.BuildingBlocks/
COPY services/horus-process-api/src/Horus.ProcessApi/Horus.ProcessApi.csproj services/horus-process-api/src/Horus.ProcessApi/
RUN dotnet restore services/horus-process-api/src/Horus.ProcessApi
COPY services/shared/ services/shared/
COPY services/horus-process-api/src/ services/horus-process-api/src/
RUN dotnet publish services/horus-process-api/src/Horus.ProcessApi -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# curl for container health checks only.
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Horus.ProcessApi.dll"]
