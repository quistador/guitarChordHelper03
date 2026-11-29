FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["GuitarChordHelper.Web.csproj", "./"]
RUN dotnet restore "GuitarChordHelper.Web.csproj"
COPY . .
RUN dotnet publish "GuitarChordHelper.Web.csproj" --configuration Release --output /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "GuitarChordHelper.Web.dll"]
