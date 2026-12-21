# Build from the repository root:
#   docker build -f deploy/docker/Dockerfile -t refacto-dotnet:local .
FROM mcr.microsoft.com/dotnet/sdk:7.0 AS build
WORKDIR /src

# Restore first so the layer is cached until a project file changes.
COPY Directory.Build.props Directory.Packages.props ./
COPY Refacto.DotNet.Controllers/*.csproj Refacto.DotNet.Controllers/
COPY Refacto.Dotnet.Data.Contracts/*.csproj Refacto.Dotnet.Data.Contracts/
COPY Refacto.Dotnet.Data.Entities/*.csproj Refacto.Dotnet.Data.Entities/
COPY Refacto.Dotnet.Data.Memory/*.csproj Refacto.Dotnet.Data.Memory/
COPY Refacto.Dotnet.Services/*.csproj Refacto.Dotnet.Services/
COPY Refacto.Dotnet.Services.Contracts/*.csproj Refacto.Dotnet.Services.Contracts/
RUN dotnet restore Refacto.DotNet.Controllers/Refacto.DotNet.Controllers.csproj

COPY . .
RUN dotnet publish Refacto.DotNet.Controllers/Refacto.DotNet.Controllers.csproj \
    --no-restore -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:7.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# Plain HTTP inside the container; TLS is terminated by the ingress.
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
# Numeric UID: the .NET 7 images have no named non-root user, and Kubernetes runAsNonRoot needs a numeric one.
USER 1000
ENTRYPOINT ["dotnet", "Refacto.DotNet.Controllers.dll"]
