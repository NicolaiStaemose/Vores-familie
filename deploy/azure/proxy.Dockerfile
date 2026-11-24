# Azure proxy image: Caddy serving the published Blazor app and forwarding /api to the backend. Build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY Directory.Build.props ./
COPY src/VoresFamilie.Web/ src/VoresFamilie.Web/
COPY contracts/ contracts/
RUN dotnet publish src/VoresFamilie.Web -c Release -o /out /p:SkipApiBuild=true

FROM caddy:2-alpine
COPY deploy/azure/Caddyfile /etc/caddy/Caddyfile
COPY --from=build /out/wwwroot /srv
EXPOSE 8080
