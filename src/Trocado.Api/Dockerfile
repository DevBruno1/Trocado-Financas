FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["src/Trocado.Api/Trocado.Api.csproj", "src/Trocado.Api/"]
COPY ["src/Trocado.Core/Trocado.Core.csproj", "src/Trocado.Core/"]
RUN dotnet restore "src/Trocado.Api/Trocado.Api.csproj"
COPY . .
WORKDIR "/src/src/Trocado.Api"
RUN dotnet build "./Trocado.Api.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Trocado.Api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Trocado.Api.dll"]
