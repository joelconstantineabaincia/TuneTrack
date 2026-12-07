FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Install Node.js & npm required by TuneTrack.csproj Tailwind CSS build targets
RUN apt-get update && \
    apt-get install -y --no-install-recommends nodejs npm && \
    rm -rf /var/lib/apt/lists/*

# Copy dependency manifests first for layer caching
COPY package.json package-lock.json tailwind.config.js ./
COPY src/TuneTrack/TuneTrack.csproj src/TuneTrack/

RUN npm ci && dotnet restore src/TuneTrack/TuneTrack.csproj

# Copy application source and publish Release build (includes Tailwind compilation)
COPY src/TuneTrack/ src/TuneTrack/
RUN dotnet publish src/TuneTrack/TuneTrack.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=
ENV PORT=8080

COPY --from=build /app/publish .

EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "TuneTrack.dll"]
