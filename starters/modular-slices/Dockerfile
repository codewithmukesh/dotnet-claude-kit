# The Api host. Build from the solution root: docker build -t modularslices-api .
# The Worker and Migrator follow the same shape; change the project path and the entry DLL.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Build settings and central package versions first, so restore is cached until they change.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/ src/
RUN dotnet publish src/Api/Api.csproj -c Release -o /app/publish -p:RestoreLockedMode=true

# Chiseled: no shell, no package manager, non-root by default.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "ModularSlices.Api.dll"]
