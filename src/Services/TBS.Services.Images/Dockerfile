# Build context is the repository root so that the central package management
# files (Directory.Build.props / Directory.Packages.props) are available.
# Build with: docker build -f src/Services/TBS.Services.Images/Dockerfile .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY src/ ./src/

RUN dotnet restore "src/Services/TBS.Services.Images/TBS.Services.Images.csproj"
RUN dotnet publish "src/Services/TBS.Services.Images/TBS.Services.Images.csproj" \
	--configuration $BUILD_CONFIGURATION \
	--no-restore \
	--output /app/publish \
	/p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080

# NetVips.Native ships self-contained libvips binaries for linux-x64, including the
# MozJPEG, libwebp and libheif/AV1 codecs, so no apt-get image codec packages are needed.
# It does link libgomp for its parallel resize paths, which is absent from the aspnet image.
USER root
RUN apt-get update \
	&& apt-get install -y --no-install-recommends libgomp1 \
	&& rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "TBS.Services.Images.dll"]
