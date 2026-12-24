FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY apps/bff/Banco.Canal/Banco.Canal.csproj apps/bff/Banco.Canal/
RUN dotnet restore apps/bff/Banco.Canal/Banco.Canal.csproj

COPY apps/bff/Banco.Canal apps/bff/Banco.Canal
RUN dotnet publish apps/bff/Banco.Canal/Banco.Canal.csproj \
    --configuration Release \
    --output /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .
COPY data/core_snapshot.json /app/data/core_snapshot.json

ENV ASPNETCORE_URLS=http://+:5080
EXPOSE 5080
USER $APP_UID
ENTRYPOINT ["dotnet", "Banco.Canal.dll"]
