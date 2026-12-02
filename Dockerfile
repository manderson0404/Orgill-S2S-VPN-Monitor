FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY OrgillS2SVpnMonitor.slnx ./
COPY src/OrgillS2SVpnMonitor/OrgillS2SVpnMonitor.csproj src/OrgillS2SVpnMonitor/
RUN dotnet restore src/OrgillS2SVpnMonitor/OrgillS2SVpnMonitor.csproj

COPY src/ src/
RUN dotnet publish src/OrgillS2SVpnMonitor/OrgillS2SVpnMonitor.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ARG BUILD_VERSION=1.0.0
ARG BUILD_CHANGES=""
ENV BUILD_VERSION=${BUILD_VERSION}
ENV BUILD_CHANGES=${BUILD_CHANGES}
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "OrgillS2SVpnMonitor.dll"]
