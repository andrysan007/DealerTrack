# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/DealerTrack.Domain/DealerTrack.Domain.csproj src/DealerTrack.Domain/
COPY src/DealerTrack.Application/DealerTrack.Application.csproj src/DealerTrack.Application/
COPY src/DealerTrack.Infrastructure/DealerTrack.Infrastructure.csproj src/DealerTrack.Infrastructure/
COPY src/DealerTrack.Web/DealerTrack.Web.csproj src/DealerTrack.Web/
COPY database/ database/

ENV NUGET_ENHANCED_MAX_NETWORK_TRY_COUNT=10

RUN --mount=type=cache,target=/root/.nuget/packages,sharing=locked \
    dotnet restore src/DealerTrack.Web/DealerTrack.Web.csproj

COPY src/ src/

RUN --mount=type=cache,target=/root/.nuget/packages,sharing=locked \
    dotnet publish src/DealerTrack.Web/DealerTrack.Web.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build --chown=1654:1654 /app/publish/ ./
COPY scripts/docker/web-entrypoint.sh /usr/local/bin/dealertrack-entrypoint.sh

ENV HOME=/home/app
RUN mkdir -p /home/app/.local/share/DealerTrack \
    && chown -R 1654:1654 /home/app /app \
    && chmod 0555 /usr/local/bin/dealertrack-entrypoint.sh

USER 1654:1654
EXPOSE 7243
ENTRYPOINT ["/bin/sh", "/usr/local/bin/dealertrack-entrypoint.sh"]
