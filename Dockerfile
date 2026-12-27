FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
# Copy all the source before restoring. In .NET 10, restoring with only the .csproj
# leaves blazor.web.js out of the published app and the page never becomes interactive.
COPY src/ src/
RUN dotnet publish src/Rookie.Web/Rookie.Web.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=5000
EXPOSE 5000
USER $APP_UID
ENTRYPOINT ["dotnet", "Rookie.Web.dll"]
