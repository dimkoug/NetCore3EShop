# One file for all three programs: docker build --build-arg PROJECT=ShopProject.MVC .
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG PROJECT
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY ShopProject.Domain/*.csproj ShopProject.Domain/
COPY ShopProject.Application/*.csproj ShopProject.Application/
COPY ShopProject.Infrastructure/*.csproj ShopProject.Infrastructure/
COPY ${PROJECT}/*.csproj ${PROJECT}/
RUN dotnet restore ${PROJECT}
COPY . .
RUN dotnet publish ${PROJECT} -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0
ARG PROJECT
ENV APP_DLL=${PROJECT}.dll
WORKDIR /app
COPY --from=build /app .
# Named volumes take over the owner of the directory they are mounted on.
RUN mkdir -p /app/wwwroot/uploaded_files /home/app/.aspnet/DataProtection-Keys \
    && chown -R app:app /app/wwwroot/uploaded_files /home/app/.aspnet
USER app
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet $APP_DLL"]
