FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /source
COPY . .
RUN dotnet restore src/Travelio.API/Travelio.API.csproj
RUN dotnet publish src/Travelio.API/Travelio.API.csproj --configuration Release --no-restore --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app
RUN mkdir -p /var/lib/travelio/keys /var/lib/travelio/evidence \
    && chown -R app:app /var/lib/travelio
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Travelio.API.dll"]
