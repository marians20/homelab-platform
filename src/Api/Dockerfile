# Build context is src/ (the Api references projects under modules/ and libs/):
#   docker build -f src/Api/Dockerfile src
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore first, so the package layer is cached until a project file changes.
# The Directory.* files hold the package versions and shared build settings restore needs.
COPY Directory.Build.props Directory.Build.targets Directory.Packages.props nuget.config ./
COPY Api/Api.csproj Api/
COPY modules/Accounts/Accounts.csproj modules/Accounts/
COPY modules/HomeAssistantBridge/HomeAssistantBridge.csproj modules/HomeAssistantBridge/
COPY modules/HomeAssistantBridge.Abstractions/HomeAssistantBridge.Abstractions.csproj modules/HomeAssistantBridge.Abstractions/
COPY modules/SensorCatalog/SensorCatalog.csproj modules/SensorCatalog/
COPY modules/Actuators/Actuators.csproj modules/Actuators/
COPY modules/Heating/Heating.csproj modules/Heating/
COPY Persistence/Persistence.csproj Persistence/
COPY libs/ConfigurationPlaceholders/ConfigurationPlaceholders.csproj libs/ConfigurationPlaceholders/
COPY libs/ErrorReporting/ErrorReporting.csproj libs/ErrorReporting/
COPY libs/LoggingAndTelemetry/LoggingAndTelemetry.csproj libs/LoggingAndTelemetry/
COPY libs/Messaging.Sensors/Messaging.Sensors.csproj libs/Messaging.Sensors/
COPY libs/RabbitMqAdapter/RabbitMqAdapter.csproj libs/RabbitMqAdapter/
COPY libs/RabbitMqAdapter.Reliability/RabbitMqAdapter.Reliability.csproj libs/RabbitMqAdapter.Reliability/
RUN dotnet restore Api/Api.csproj

COPY . .
RUN dotnet publish Api/Api.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Api.dll"]
