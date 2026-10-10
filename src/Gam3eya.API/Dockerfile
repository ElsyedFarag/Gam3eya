# Build context must be the repository root (see docker-compose.yml's
# `context: .` for this service) - not src/Gam3eya.API - because this
# needs to COPY every project the API references (Application,
# Infrastructure, Domain, Contracts), not just the API project itself.

# ---- restore & build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy csproj files first (and the two Directory.*.props at the repo
# root, which every project's build depends on for shared TFM settings
# and centrally-managed package versions) so `dotnet restore` is cached
# in its own Docker layer - it only reruns when a .csproj actually
# changes, not on every source-code edit.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Gam3eya.Domain/*.csproj src/Gam3eya.Domain/
COPY src/Gam3eya.Application/*.csproj src/Gam3eya.Application/
COPY src/Gam3eya.Infrastructure/*.csproj src/Gam3eya.Infrastructure/
COPY src/Gam3eya.Contracts/*.csproj src/Gam3eya.Contracts/
COPY src/Gam3eya.API/*.csproj src/Gam3eya.API/
RUN dotnet restore src/Gam3eya.API/Gam3eya.API.csproj

COPY src/ src/
RUN dotnet publish src/Gam3eya.API/Gam3eya.API.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# curl is needed for the HEALTHCHECK below and for docker-compose's own
# service_healthy check on this container - the base aspnet image doesn't
# include it.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

# Avatar uploads (see LocalAvatarStorageService) land in
# wwwroot/uploads/avatars - mounted as a volume in docker-compose.yml so
# they survive a container recreate instead of vanishing with it.
RUN mkdir -p /app/wwwroot/uploads/avatars

# KYC identity documents (see LocalKycDocumentStorageService) - outside
# wwwroot on purpose (see that class's doc comment), also mounted as a
# volume in docker-compose.yml.
RUN mkdir -p /app/kyc-uploads

# Runs as the container's own non-root user rather than root, in case a
# future dependency vulnerability turns into a container-escape attempt -
# the "app" user/group ships in the base image for exactly this.
RUN chown -R app:app /app/wwwroot /app/kyc-uploads
USER app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl -f http://localhost:8080/health/live || exit 1

ENTRYPOINT ["dotnet", "Gam3eya.API.dll"]
