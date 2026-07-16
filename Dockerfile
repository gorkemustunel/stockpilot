FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["StockPilot.sln", "."]
COPY ["StockPilot.Web/StockPilot.Web.csproj", "StockPilot.Web/"]
COPY ["StockPilot.Infrastructure/StockPilot.Infrastructure.csproj", "StockPilot.Infrastructure/"]
COPY ["StockPilot.Application/StockPilot.Application.csproj", "StockPilot.Application/"]
COPY ["StockPilot.Domain/StockPilot.Domain.csproj", "StockPilot.Domain/"]
COPY ["StockPilot.Shared/StockPilot.Shared.csproj", "StockPilot.Shared/"]
COPY ["StockPilot.Tests/StockPilot.Tests.csproj", "StockPilot.Tests/"]

RUN dotnet restore "StockPilot.sln"

COPY . .
WORKDIR /src/StockPilot.Web
RUN dotnet publish "StockPilot.Web.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .
RUN mkdir -p /app/logs

ENTRYPOINT ["dotnet", "StockPilot.Web.dll"]
