# syntax=docker/dockerfile:1
# Compose `full` profile (specs/15-deployment): API serving the built SPA (same origin) + migrator bundle.

FROM node:24-alpine AS spa
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY contracts /src/contracts
COPY frontend ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY backend/global.json backend/Directory.Build.props backend/Directory.Packages.props backend/Nexora.slnx backend/
COPY .editorconfig dotnet-tools.json ./
COPY backend/src backend/src
RUN dotnet restore backend/src/Nexora.Api/Nexora.Api.csproj
RUN dotnet publish backend/src/Nexora.Api/Nexora.Api.csproj -c Release --no-restore -o /app
COPY --from=spa /src/frontend/dist /app/wwwroot
RUN dotnet tool restore \
 && dotnet ef migrations bundle --project backend/src/Nexora.Migrations --configuration Release \
      --self-contained -r linux-x64 --output /migrator/efbundle --force

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0 AS migrator
WORKDIR /migrator
COPY --from=build /migrator/efbundle .
USER $APP_UID
ENTRYPOINT ["/bin/sh", "-c", "exec ./efbundle --connection \"$ConnectionStrings__Migrations\""]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS api
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8443
ENTRYPOINT ["dotnet", "Nexora.Api.dll"]
