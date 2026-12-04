FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["KingsKictchen/KingsKitchen.Api.csproj", "KingsKictchen/"]
RUN dotnet restore "KingsKictchen/KingsKitchen.Api.csproj"

COPY . .
RUN dotnet publish "KingsKictchen/KingsKitchen.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

EXPOSE 8080
CMD ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} dotnet KingsKitchen.Api.dll"]
