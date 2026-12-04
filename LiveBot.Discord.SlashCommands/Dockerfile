#See https://aka.ms/containerfastmode to understand how Visual Studio uses this Dockerfile to build your images for faster debugging.

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080
EXPOSE 8443
ENV ASPNETCORE_URLS="http://+:8080"
ENV LiveBot_connectionstring=""
ENV LiveBot_token=""
ENV LiveBot_publickey=""
ENV LiveBot_testguild=""
ENV LiveBot_TwitchClientId=""
ENV LiveBot_TwitchClientSecret=""
ENV LiveBot_IsDebug=""
ENV LiveBot_LogEnvironment=""
ENV LiveBot_datadogapikey=""
ENV RabbitMQ_URL=""
ENV RabbitMQ_Username=""
ENV RabbitMQ_Password=""
ENV LiveBot_BotsForDiscord_API=""
ENV LiveBot_BotsOnDiscord_API=""
ENV LiveBot_DiscordBotList_API=""
ENV LiveBot_DiscordBots_API=""
ENV LiveBot_TopGG_API=""
ENV Redis_connectionstring=""
ENV HEALTHCHECK_PATH="/healthz/live"
# Npgsql 10 tries GSSAPI encryption by default, and without libgssapi_krb5 in this image the attempt logs a library load error.
ENV PGGSSENCMODE="disable"

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["nuget.config", "."]
COPY ["LiveBot.Discord.SlashCommands/LiveBot.Discord.SlashCommands.csproj", "LiveBot.Discord.SlashCommands/"]
COPY ["LiveBot.Core.HealthCheck/LiveBot.Core.HealthCheck.csproj", "LiveBot.Core.HealthCheck/"]
RUN dotnet restore "LiveBot.Discord.SlashCommands/LiveBot.Discord.SlashCommands.csproj" \
    && dotnet restore "LiveBot.Core.HealthCheck/LiveBot.Core.HealthCheck.csproj"
COPY . .
WORKDIR "/src/LiveBot.Discord.SlashCommands"
RUN dotnet build "LiveBot.Discord.SlashCommands.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "LiveBot.Discord.SlashCommands.csproj" -c Release -o /app/publish
# Publish healthcheck alongside app
RUN dotnet publish "/src/LiveBot.Core.HealthCheck/LiveBot.Core.HealthCheck.csproj" -c Release -o /app/healthcheck-publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
# Include healthcheck app (folder and root-level files for compatibility)
COPY --from=publish /app/healthcheck-publish /app/healthcheck
COPY --from=publish /app/healthcheck-publish/LiveBot.Core.HealthCheck.* /app/
# Probes liveness, not readiness, so an outage outside the container cannot mark it unhealthy. The start period covers
# migrations, which run before the HTTP server listens.
HEALTHCHECK --interval=30s --timeout=10s --start-period=120s --retries=5 CMD ["dotnet", "/app/healthcheck/LiveBot.Core.HealthCheck.dll"]
ENTRYPOINT ["dotnet", "LiveBot.Discord.SlashCommands.dll"]
