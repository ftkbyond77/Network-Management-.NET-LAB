FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/NetworkManagement.Domain/*.csproj src/NetworkManagement.Domain/
COPY src/NetworkManagement.Application/*.csproj src/NetworkManagement.Application/
COPY src/NetworkManagement.Infrastructure/*.csproj src/NetworkManagement.Infrastructure/
COPY src/NetworkManagement.Worker/*.csproj src/NetworkManagement.Worker/
RUN dotnet restore src/NetworkManagement.Worker
COPY src src
RUN dotnet publish src/NetworkManagement.Worker -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/runtime:10.0
# libpcap reads the packets of a Linux host. See docs/deployment/native-collector.md.
RUN apt-get update && apt-get install -y --no-install-recommends libpcap0.8 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "NetworkManagement.Worker.dll"]
