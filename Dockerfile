# ---------- build
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/InsiMAX/InsiMAX.csproj src/InsiMAX/
RUN dotnet restore src/InsiMAX/InsiMAX.csproj
COPY src/ src/
RUN dotnet publish src/InsiMAX/InsiMAX.csproj -c Release -o /app --no-restore

# ---------- runtime
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production \
    TZ=America/Sao_Paulo \
    PORT=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "InsiMAX.dll"]
