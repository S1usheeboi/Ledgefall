# Build from the repository root: docker build -f Server/Dockerfile -t ledgefall-server .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Assets/Ledgefall/Simulation Assets/Ledgefall/Simulation
COPY Assets/Ledgefall/Netcode Assets/Ledgefall/Netcode
COPY Server Server
RUN dotnet publish Server/Ledgefall.Server.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/runtime:11.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 7777/tcp 7777/udp
ENTRYPOINT ["./ledgefall-server"]
