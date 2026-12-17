# Stage 1: Build and publish
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

# Copy build props and project files first for restore layer caching
COPY Directory.Build.props ./
COPY src/MiniErp.Domain/MiniErp.Domain.csproj src/MiniErp.Domain/
COPY src/MiniErp.Application/MiniErp.Application.csproj src/MiniErp.Application/
COPY src/MiniErp.Infrastructure/MiniErp.Infrastructure.csproj src/MiniErp.Infrastructure/
COPY src/MiniErp.Api/MiniErp.Api.csproj src/MiniErp.Api/

RUN dotnet restore src/MiniErp.Api/MiniErp.Api.csproj

# Copy source code and publish
COPY src/ src/
RUN dotnet publish src/MiniErp.Api/MiniErp.Api.csproj \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false \
    --no-restore

# Stage 2: Minimal non-root runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

# Install ICU libs and timezone data for full .NET globalization & Npgsql support
RUN apk add --no-cache icu-libs tzdata

ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    ASPNETCORE_HTTP_PORTS=8080

COPY --from=build /app/publish ./

EXPOSE 8080

USER $APP_UID

HEALTHCHECK --interval=15s --timeout=5s --start-period=15s --retries=3 \
    CMD wget -qO- http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "MiniErp.Api.dll"]

