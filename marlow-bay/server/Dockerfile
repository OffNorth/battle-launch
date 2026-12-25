# Relais Internet de Marlow Bay. À construire depuis le dossier marlow-bay : docker build -f server/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY core/Relay.cs core/
COPY server/Server.csproj server/Program.cs server/
RUN dotnet publish server/Server.csproj -c Release -o /out
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /out .
USER app
ENV PORT=8080 DOTNET_gcServer=0
EXPOSE 8080
CMD ["dotnet", "MarlowServer.dll"]
