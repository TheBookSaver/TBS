# Build context is the repository root so that the central package management
# files (Directory.Build.props / Directory.Packages.props) are available.
# Build with: docker build -f src/Services/TBS.Services.CorrelationSync/Dockerfile .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY src/ ./src/

RUN dotnet restore "src/Services/TBS.Services.CorrelationSync/TBS.Services.CorrelationSync.csproj"
RUN dotnet publish "src/Services/TBS.Services.CorrelationSync/TBS.Services.CorrelationSync.csproj" \
	--configuration $BUILD_CONFIGURATION \
	--no-restore \
	--output /app/publish \
	/p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "TBS.Services.CorrelationSync.dll"]
