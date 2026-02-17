# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy only the main project file for layer caching
COPY OvensHug.csproj ./
RUN dotnet restore OvensHug.csproj

# Copy everything except test project and publish
COPY . .
RUN dotnet publish OvensHug.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Production environment settings
ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=8080
ENV DOTNET_EnableDiagnostics=0

EXPOSE 8080

# Use non-root user for security
USER app

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "OvensHug.dll"]
