FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source
COPY src/ej2-documenteditor-server/ej2-documenteditor-server.csproj src/ej2-documenteditor-server/NuGet.Config ./
RUN dotnet restore
COPY src/ej2-documenteditor-server/ ./
RUN dotnet publish -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
# Port 80, which every deployment already routes to. Docker lets a non-root user bind it
# (net.ipv4.ip_unprivileged_port_start is 0 in a container's own network namespace).
ENV ASPNETCORE_HTTP_PORTS=80
USER $APP_UID
ENTRYPOINT ["dotnet", "ej2-documenteditor-server.dll"]
