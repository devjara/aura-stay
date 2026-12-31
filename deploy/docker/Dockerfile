# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /repo
COPY global.json Directory.Build.props ./
COPY src/AuraStay.Modules.Contracts/*.csproj src/AuraStay.Modules.Contracts/
COPY src/AuraStay.Invoicing/*.csproj src/AuraStay.Invoicing/
COPY src/AuraStay.Web/*.csproj src/AuraStay.Web/
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet restore src/AuraStay.Web/AuraStay.Web.csproj -r linux-musl-x64 -p:PublishReadyToRun=true
COPY src/ src/
ARG VERSION=0.0.0-local
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/AuraStay.Web/AuraStay.Web.csproj -c Release -r linux-musl-x64 --self-contained false --no-restore \
    -p:PublishReadyToRun=true -p:DebugType=none -p:Version=$VERSION -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
RUN apk add --no-cache icu-libs icu-data-full tzdata \
    && mkdir -p /data/keys && chown -R app:app /data
WORKDIR /app
COPY --from=build /out ./
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
    DataProtection__KeysPath=/data/keys \
    DOTNET_gcServer=0 \
    DOTNET_GCConserveMemory=5 \
    DOTNET_EnableDiagnostics=0
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "AuraStay.Web.dll"]
