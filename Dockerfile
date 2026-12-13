# Build stage: the SDK is pinned by global.json (10.0.100, rollForward latestFeature).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig DamageAssessment.slnx ./
COPY src/DamageAssessment.Domain/*.csproj src/DamageAssessment.Domain/
COPY src/DamageAssessment.Application/*.csproj src/DamageAssessment.Application/
COPY src/DamageAssessment.Infrastructure/*.csproj src/DamageAssessment.Infrastructure/
COPY src/DamageAssessment.Api/*.csproj src/DamageAssessment.Api/
RUN dotnet restore src/DamageAssessment.Api/DamageAssessment.Api.csproj
COPY src/ src/
RUN dotnet publish src/DamageAssessment.Api/DamageAssessment.Api.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
# The aspnet image listens on 8080 and runs as a non-root user by default.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "DamageAssessment.Api.dll"]
