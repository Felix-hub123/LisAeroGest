
using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;
using Xunit;

namespace LisAeroGest.Tests.Fixtures
{
    /// <summary>
    /// Fixture responsável por disponibilizar uma instância
    /// partilhada do SQL Server aos testes de integração.
    /// </summary>
    /// <remarks>
    /// Utiliza o Testcontainers para criar automaticamente
    /// um container Docker SQL Server.
    ///
    /// O container é iniciado antes da execução dos testes
    /// e eliminado quando todos os testes da classe terminarem.
    ///
    /// Cada teste pode utilizar uma base de dados independente,
    /// apesar de partilhar o mesmo servidor SQL.
    /// </remarks>
    public class SqlServerFixture : IAsyncLifetime
    {
        /// <summary>
        /// Container SQL Server partilhado pelos testes.
        /// </summary>
        private readonly MsSqlContainer _container =
            new MsSqlBuilder()
                .WithImage(
                    "mcr.microsoft.com/mssql/server:2022-latest")
                .Build();

        /// <summary>
        /// Inicializa o container SQL Server antes da
        /// execução dos testes que utilizam esta Fixture.
        /// </summary>
        /// <returns>
        /// Uma tarefa assíncrona que representa
        /// a inicialização da infraestrutura.
        /// </returns>
        public async Task InitializeAsync()
        {
            // Inicia o container e aguarda até que
            // o SQL Server esteja disponível.

            await _container.StartAsync();
        }

        /// <summary>
        /// Obtém a string de ligação ao servidor SQL
        /// disponibilizado pelo Testcontainers.
        /// </summary>
        /// <returns>
        /// String de ligação ao SQL Server temporário.
        /// </returns>
        public string GetConnectionString()
        {
            // Obtém automaticamente o endereço,
            // a porta e as credenciais do container.

            return _container.GetConnectionString();
        }

        /// <summary>
        /// Gera uma string de ligação para uma base
        /// de dados exclusiva de um teste.
        /// </summary>
        /// <remarks>
        /// O identificador único evita conflitos entre
        /// bases de dados utilizadas por diferentes testes.
        ///
        /// Este método não cria a base de dados.
        /// A criação será efetuada através das migrations.
        /// </remarks>
        /// <returns>
        /// String de ligação com um nome de base
        /// de dados exclusivo.
        /// </returns>
        public string CreateDatabaseConnectionString()
        {
            // Utiliza a string de ligação do servidor
            // SQL Server partilhado.

            var connectionString =
                new SqlConnectionStringBuilder(
                    _container.GetConnectionString());

            // Gera um nome diferente para cada base
            // de dados temporária.

            connectionString.InitialCatalog =
                $"LisAeroGestTest_{Guid.NewGuid():N}";

            // Devolve a nova configuração de ligação.

            return connectionString.ConnectionString;
        }

        /// <summary>
        /// Liberta os recursos utilizados pela Fixture
        /// após a execução dos testes.
        /// </summary>
        /// <returns>
        /// Uma tarefa assíncrona que representa
        /// a eliminação da infraestrutura temporária.
        /// </returns>
        public async Task DisposeAsync()
        {
            // Elimina o container SQL Server
            // e as bases de dados temporárias nele criadas.

            await _container.DisposeAsync();
        }
    }
}
