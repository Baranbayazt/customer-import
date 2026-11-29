# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Restore first so the package layer is cached until a project file changes.
COPY Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/CustomerImport.Domain/CustomerImport.Domain.csproj src/CustomerImport.Domain/
COPY src/CustomerImport.Application/CustomerImport.Application.csproj src/CustomerImport.Application/
COPY src/CustomerImport.Infrastructure/CustomerImport.Infrastructure.csproj src/CustomerImport.Infrastructure/
COPY src/CustomerImport.Api/CustomerImport.Api.csproj src/CustomerImport.Api/
RUN dotnet restore src/CustomerImport.Api/CustomerImport.Api.csproj
COPY src/ src/
RUN dotnet publish src/CustomerImport.Api/CustomerImport.Api.csproj -c Release -o /app --no-restore

# The default (Ubuntu-based) runtime image includes tzdata and ICU, needed for Europe/Istanbul and Turkish text.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /app/uploads && chown "$APP_UID" /app/uploads
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080 \
    Storage__RootPath=/app/uploads
EXPOSE 8080
ENTRYPOINT ["dotnet", "CustomerImport.Api.dll"]
