FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH=amd64
WORKDIR /src

COPY backend/PersephonesSentinel.sln backend/
COPY backend/src/PersephonesSentinel.Domain/PersephonesSentinel.Domain.csproj backend/src/PersephonesSentinel.Domain/
COPY backend/src/PersephonesSentinel.Application/PersephonesSentinel.Application.csproj backend/src/PersephonesSentinel.Application/
COPY backend/src/PersephonesSentinel.Infrastructure/PersephonesSentinel.Infrastructure.csproj backend/src/PersephonesSentinel.Infrastructure/
COPY backend/src/PersephonesSentinel.Api/PersephonesSentinel.Api.csproj backend/src/PersephonesSentinel.Api/

RUN RID=$([ "$TARGETARCH" = "arm64" ] && echo "linux-arm64" || echo "linux-x64") \
    && dotnet restore backend/src/PersephonesSentinel.Api/PersephonesSentinel.Api.csproj -r "$RID"

COPY backend/src/ backend/src/
RUN RID=$([ "$TARGETARCH" = "arm64" ] && echo "linux-arm64" || echo "linux-x64") \
    && dotnet publish backend/src/PersephonesSentinel.Api/PersephonesSentinel.Api.csproj \
    -c Release \
    -r "$RID" \
    --no-self-contained \
    -o /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN mkdir -p /data/db /data/photos/originals /data/photos/thumbnails /data/backups \
    && chown -R $APP_UID:$APP_UID /data

USER $APP_UID
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
ENV Sentinel__Database__ConnectionString="Data Source=/data/db/sentinel.db"
EXPOSE 8080

ENTRYPOINT ["dotnet", "PersephonesSentinel.Api.dll"]
