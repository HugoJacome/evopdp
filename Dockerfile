# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props EvoPdp.sln .editorconfig ./
COPY src/ src/
RUN dotnet publish src/EvoPdp.Api/EvoPdp.Api.csproj -c Release -o /out/api /p:UseAppHost=false \
 && dotnet publish src/EvoPdp.Worker/EvoPdp.Worker.csproj -c Release -o /out/worker /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS app
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 DOTNET_CLI_TELEMETRY_OPTOUT=1
COPY --from=build /out/api .
RUN mkdir -p /data/keys && chown -R app:app /data
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "EvoPdp.Api.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS worker
WORKDIR /app
COPY --from=build /out/worker .
USER app
ENTRYPOINT ["dotnet", "EvoPdp.Worker.dll"]
