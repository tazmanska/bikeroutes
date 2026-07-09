# syntax=docker/dockerfile:1

# ---- 1. Build frontendu (React + Vite) ----
FROM node:20-alpine AS frontend
WORKDIR /src/frontend
COPY frontend/package*.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

# ---- 2. Build backendu (.NET) ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend
WORKDIR /src
COPY backend/ ./backend/
RUN dotnet publish backend/BikeRoutes.Api.csproj -c Release -o /app/publish

# ---- 3. Obraz runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=backend /app/publish ./
# Zbudowany frontend trafia do wwwroot, skąd serwuje go ASP.NET Core.
COPY --from=frontend /src/frontend/dist ./wwwroot
ENV ASPNETCORE_URLS=http://+:8200
EXPOSE 8200
ENTRYPOINT ["dotnet", "BikeRoutes.Api.dll"]
