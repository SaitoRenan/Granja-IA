# 1) Compila com o SDK completo
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS compilar
WORKDIR /app
COPY Directory.Build.props Directory.Packages.props ./
COPY src/ src/
COPY modelos/ modelos/
RUN dotnet publish src/Granja.Api -c Release -o /pronto

# 2) Roda só com o necessário, sem ser administrador
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=compilar /pronto .
# O banco local fica aqui. Monte um volume nesta pasta para não perder os dados.
RUN mkdir /dados && chown app /dados
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true Banco__Arquivo=/dados/granja.db
USER app
EXPOSE 8080
# A hospedagem escolhe a porta pela variável PORT. Sem ela, usa a 8080.
CMD ["sh", "-c", "ASPNETCORE_HTTP_PORTS=${PORT:-8080} dotnet Granja.Api.dll"]
