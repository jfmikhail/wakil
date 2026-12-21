# Build the Angular client
FROM node:22-alpine AS client
WORKDIR /client
COPY client/package*.json ./
RUN npm install --no-audit --no-fund
COPY client/ ./
RUN npx ng build --configuration production

# Build the .NET API
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS api
WORKDIR /src
COPY src/ ./src/
COPY aspire/ ./aspire/
COPY Wakil.sln ./
RUN dotnet restore src/Wakil.Api/Wakil.Api.csproj
RUN dotnet publish src/Wakil.Api -c Release -o /app/publish --no-restore

# Runtime
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=api /app/publish ./
COPY --from=client /client/dist/client/browser ./wwwroot
ENV ASPNETCORE_URLS=http://0.0.0.0:10000
EXPOSE 10000
ENTRYPOINT ["dotnet", "Wakil.Api.dll"]
