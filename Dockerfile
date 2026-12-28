FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY O2BanSurvey.csproj ./
RUN dotnet restore O2BanSurvey.csproj
COPY . ./
RUN dotnet publish O2BanSurvey.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
EXPOSE 8086
ENTRYPOINT ["dotnet", "O2BanSurvey.dll"]
