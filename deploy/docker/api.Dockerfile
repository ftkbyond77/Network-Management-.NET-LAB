FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Project files first: packages are downloaded again only when these change.
COPY src/NetworkManagement.Domain/*.csproj src/NetworkManagement.Domain/
COPY src/NetworkManagement.Application/*.csproj src/NetworkManagement.Application/
COPY src/NetworkManagement.Infrastructure/*.csproj src/NetworkManagement.Infrastructure/
COPY src/NetworkManagement.API/*.csproj src/NetworkManagement.API/
RUN dotnet restore src/NetworkManagement.API
COPY src src
RUN dotnet publish src/NetworkManagement.API -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# ping: .NET uses it when the program is not root. curl: for the health check.
RUN apt-get update && apt-get install -y --no-install-recommends iputils-ping curl && rm -rf /var/lib/apt/lists/* \
 # A plain copy loses the file capability, which would stop ping from starting in a
 # container without capabilities. Docker allows ping sockets without it.
 && cp /usr/bin/ping /usr/bin/ping.plain && mv /usr/bin/ping.plain /usr/bin/ping
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=5s --start-period=60s --retries=6 CMD curl -fsS http://localhost:8080/health/ready || exit 1
ENTRYPOINT ["dotnet", "NetworkManagement.API.dll"]
