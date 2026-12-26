FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/MarketResearchPortal.Web/*.csproj ./app/
RUN dotnet restore ./app/*.csproj
COPY src/MarketResearchPortal.Web/ ./app/
WORKDIR /src/app
RUN dotnet publish -c Release -o /out
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
EXPOSE 8086
ENTRYPOINT ["dotnet","MarketResearchPortal.Web.dll"]