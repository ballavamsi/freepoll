#See https://aka.ms/containerfastmode to understand how Visual Studio uses this Dockerfile to build your images for faster debugging.

# Image paths moved from mcr.microsoft.com/dotnet/core/* to mcr.microsoft.com/dotnet/*
# after .NET Core 3.1; the old paths receive no updates.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
# The app listens on $PORT (see CMD). 3306 was MySQL's port, not this service's.
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["freepoll/freepoll.csproj", "freepoll/"]
RUN dotnet restore "freepoll/freepoll.csproj"
COPY . .
WORKDIR "/src/freepoll"
RUN dotnet build "freepoll.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "freepoll.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
CMD ASPNETCORE_URLS=http://*:${PORT:-8080} dotnet freepoll.dll
