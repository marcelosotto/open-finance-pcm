# syntax=docker/dockerfile:1.7
# Imagem do Validador PCM: ingestor, worker e API, escolhidos por Pcm__Papeis (ADR-006, spec 001).

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/ src/
# O contrato da API vai embutido no assembly do serviço e sai em /swagger.
COPY openapi/ openapi/
RUN dotnet restore src/Pcm.Host/Pcm.Host.csproj
RUN dotnet publish src/Pcm.Host/Pcm.Host.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Pcm.Host.dll"]
