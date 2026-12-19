FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish YikiYikiGang.csproj -c Release -o /out/site
RUN dotnet publish server/YikiYikiGang.Api.csproj -c Release -o /out/api

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out/api .
COPY --from=build /out/site/wwwroot ./wwwroot
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
CMD ["dotnet", "YikiYikiGang.Api.dll"]