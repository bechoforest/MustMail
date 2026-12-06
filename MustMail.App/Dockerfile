# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:10.0-resolute AS base
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*
#USER 1000:1000
WORKDIR /app
EXPOSE 5000


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:10.0-resolute AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["MustMail.App/MustMail.App.csproj", "MustMail.App/"]
RUN dotnet restore "MustMail.App/MustMail.App.csproj"
COPY . .
WORKDIR "/src/MustMail.App"
RUN dotnet build "MustMail.App.csproj" -c "$BUILD_CONFIGURATION" -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
ARG TARGETARCH=amd64
RUN dotnet publish "MustMail.App.csproj" -c "$BUILD_CONFIGURATION" -o /app/publish --os linux -a "$TARGETARCH" --self-contained false /p:UseAppHost=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
LABEL org.opencontainers.image.source="https://github.com/bechoforest/MustMail" \
      org.opencontainers.image.licenses="AGPL-3.0-only"
WORKDIR /app
COPY --from=publish /app/publish .
HEALTHCHECK CMD ["curl", "--fail", "http://localhost:5000/healthz"]
ENTRYPOINT ["dotnet", "MustMail.App.dll"]