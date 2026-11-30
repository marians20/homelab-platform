# Build context is src/ (the Api references projects under modules/ and libs/):
#   docker build -f src/Api/Dockerfile src
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore first, so the package layer is cached until a project file changes.
COPY Api/Api.csproj Api/
COPY modules/HomeAssistantBridge/HomeAssistantBridge.csproj modules/HomeAssistantBridge/
COPY modules/HomeAssistantBridge.Abstractions/HomeAssistantBridge.Abstractions.csproj modules/HomeAssistantBridge.Abstractions/
COPY libs/ConfigurationPlaceholders/ConfigurationPlaceholders.csproj libs/ConfigurationPlaceholders/
RUN dotnet restore Api/Api.csproj

COPY . .
RUN dotnet publish Api/Api.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Api.dll"]
