# One-shot migration job image. Runs to completion and exits, so it uses the
# runtime image rather than the ASP.NET image and exposes no port.
# Build context is the repository root for central package management.
# Build with: docker build -f src/Tools/TBS.Tools.Migrator/Dockerfile .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY src/ ./src/

RUN dotnet restore "src/Tools/TBS.Tools.Migrator/TBS.Tools.Migrator.csproj"
RUN dotnet publish "src/Tools/TBS.Tools.Migrator/TBS.Tools.Migrator.csproj" \
	--configuration $BUILD_CONFIGURATION \
	--no-restore \
	--output /app/publish \
	/p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "TBS.Tools.Migrator.dll"]
