FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project files first for Docker layer caching
COPY src/ReziHub.Api/ReziHub.Api.csproj src/ReziHub.Api/
COPY src/ReziHub.Analytics.FSharp/ReziHub.Analytics.FSharp.fsproj src/ReziHub.Analytics.FSharp/
RUN dotnet restore src/ReziHub.Api/ReziHub.Api.csproj

# Copy source code and CSV seed data (required by .csproj CopyToOutputDirectory rule)
COPY src/ReziHub.Api/ src/ReziHub.Api/
COPY src/ReziHub.Analytics.FSharp/ src/ReziHub.Analytics.FSharp/
COPY data/ data/

RUN dotnet publish src/ReziHub.Api/ReziHub.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080

USER $APP_UID
ENTRYPOINT ["dotnet", "ReziHub.Api.dll"]
