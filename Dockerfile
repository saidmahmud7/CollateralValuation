FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY CollateralValuation.sln ./
COPY src/CollateralValuation.Domain/*.csproj src/CollateralValuation.Domain/
COPY src/CollateralValuation.Application/*.csproj src/CollateralValuation.Application/
COPY src/CollateralValuation.Infrastructure/*.csproj src/CollateralValuation.Infrastructure/
COPY src/CollateralValuation.Web/*.csproj src/CollateralValuation.Web/
RUN dotnet restore
COPY . .
RUN dotnet publish src/CollateralValuation.Web -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "CollateralValuation.Web.dll"]
