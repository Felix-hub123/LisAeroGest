using LisAeroGest.Data;
using LisAeroGest.Data.Entities;
using LisAeroGest.Data.Repositories;
using LisAeroGest.Tests.Fixtures;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LisAeroGest.Tests.IntegrationTests
{
    /// <summary>
    /// Classe responsável pelos testes de integração
    /// da infraestrutura de dados do LisAeroGest.
    /// </summary>
    /// <remarks>
    /// Utiliza uma Fixture para partilhar um único container
    /// SQL Server entre todos os testes desta classe.
    ///
    /// Cada teste que necessita de persistência utiliza
    /// uma base de dados independente.
    ///
    /// Esta abordagem reduz o tempo de execução e
    /// o consumo de recursos computacionais.
    /// </remarks>
    public class AirportIntegrationTests
        : IClassFixture<SqlServerFixture>
    {
        /// <summary>
        /// Instância da Fixture responsável pela gestão
        /// do container SQL Server.
        /// </summary>
        private readonly SqlServerFixture _fixture;

        /// <summary>
        /// Inicializa a classe de testes através
        /// da injeção da Fixture pelo xUnit.
        /// </summary>
        /// <param name="fixture">
        /// Instância partilhada da infraestrutura SQL Server.
        /// </param>
        public AirportIntegrationTests(
            SqlServerFixture fixture)
        {
            // O xUnit fornece automaticamente a Fixture.
            // Não precisamos de criar uma nova instância.

            _fixture = fixture;
        }


        // =================================================
        // TESTE 1 - VALIDAÇÃO DA INFRAESTRUTURA
        // =================================================

        /// <summary>
        /// Verifica se é possível estabelecer uma ligação
        /// ao SQL Server disponibilizado pela Fixture.
        /// </summary>
        /// <returns>
        /// Uma tarefa assíncrona que representa
        /// a execução do teste.
        /// </returns>
        [Fact]
        public async Task SqlServerContainer_ShouldStart()
        {
            // ARRANGE
            // Obtém a string de ligação do container
            // previamente iniciado pela Fixture.

            await using var connection =
                new SqlConnection(
                    _fixture.GetConnectionString());

            // ACT
            // Estabelece uma ligação real ao SQL Server.

            await connection.OpenAsync();

            // ASSERT
            // Confirma que a ligação foi estabelecida.

            Assert.Equal(
                System.Data.ConnectionState.Open,
                connection.State);

            // CLEANUP
            // Apenas a ligação é libertada.
            // O container permanece disponível
            // para os restantes testes.
        }


        // =================================================
        // TESTE 2 - VALIDAÇÃO DAS MIGRATIONS
        // =================================================

        /// <summary>
        /// Verifica se todas as migrations do SQL Server
        /// podem ser aplicadas numa base de dados vazia.
        /// </summary>
        /// <remarks>
        /// Utiliza uma base de dados exclusiva,
        /// criada dentro do servidor SQL partilhado.
        /// </remarks>
        /// <returns>
        /// Uma tarefa assíncrona que representa
        /// a validação das migrations.
        /// </returns>
        [Fact]
        public async Task Database_ShouldApplyMigrations()
        {
            // ARRANGE
            // Gera uma string de ligação com um nome
            // de base de dados exclusivo deste teste.

            var connectionString =
                _fixture.CreateDatabaseConnectionString();

            // ACT
            // Aplica sequencialmente as migrations
            // do DataContext e do DataContextSqlServer.

            await ApplyAllMigrationsAsync(
                connectionString);

            // Configura o Entity Framework para utilizar
            // a base de dados exclusiva deste teste.

            var options =
                new DbContextOptionsBuilder<DataContext>()
                    .UseSqlServer(connectionString)
                    .Options;

            await using var context = new DataContext(
                options,
                new HttpContextAccessor());

            // ASSERT
            // Confirma que a base de dados está disponível.

            Assert.True(
                await context.Database.CanConnectAsync());

            // Executa consultas reais às tabelas.
            // Caso alguma tabela não exista,
            // o SQL Server devolve uma exceção.

            await context.Airports.CountAsync();

            await context.FlightCommunications.CountAsync();

            await context.AuditLogs.CountAsync();
        }


        // =================================================
        // TESTE 3 - VALIDAÇÃO DO AIRPORTREPOSITORY
        // =================================================

        /// <summary>
        /// Verifica se o AirportRepository consegue
        /// localizar um aeroporto pelo código IATA.
        /// </summary>
        /// <remarks>
        /// Valida a integração entre Entity Framework,
        /// SQL Server, repositório e auditoria automática.
        ///
        /// Utiliza contextos independentes para escrita
        /// e leitura dos dados.
        /// </remarks>
        /// <returns>
        /// Uma tarefa assíncrona que representa
        /// a execução do teste de integração.
        /// </returns>
        [Fact]
        public async Task GetByIATACodeAsync_ShouldReturnAirport()
        {
            // =============================================
            // ARRANGE - PREPARAÇÃO DA BASE DE DADOS
            // =============================================

            // Gera uma base de dados diferente daquela
            // utilizada no teste das migrations.

            var connectionString =
                _fixture.CreateDatabaseConnectionString();

            // Aplica todas as migrations necessárias.

            await ApplyAllMigrationsAsync(
                connectionString);

            // Configura o contexto habitual da aplicação.

            var options =
                new DbContextOptionsBuilder<DataContext>()
                    .UseSqlServer(connectionString)
                    .Options;

            // Cria um aeroporto fictício em memória.

            var airport = new Airport
            {
                Name = "Aeroporto de Teste",
                City = "Lisboa",
                Country = "Portugal",
                IATACode = "XQZ",
                ImageId = Guid.Empty,
                WasDeleted = false,
                DefaultFee = 25.00m
            };

            // Cria um contexto dedicado à escrita.

            await using (var context = new DataContext(
                options,
                new HttpContextAccessor()))
            {
                // Adiciona o aeroporto ao Change Tracker.

                context.Set<Airport>().Add(airport);

                // Guarda o aeroporto no SQL Server.
                // Executa igualmente a lógica de
                // auditoria automática do LisAeroGest.

                await context.SaveChangesAsync();
            }

            // =============================================
            // ACT - EXECUÇÃO DO REPOSITÓRIO
            // =============================================

            // Cria um contexto independente para leitura.
            // Evita depender das entidades anteriormente
            // rastreadas pelo contexto de escrita.

            await using var readContext =
                new DataContext(
                    options,
                    new HttpContextAccessor());

            // Instancia o repositório real da aplicação.

            var repository =
                new AirportRepository(readContext);

            // Executa a consulta pelo código IATA.

            var result =
                await repository.GetByIATACodeAsync("XQZ");

            // =============================================
            // ASSERT - VALIDAÇÃO DOS DADOS
            // =============================================

            Assert.NotNull(result);

            Assert.Equal(airport.Id, result.Id);

            Assert.Equal("XQZ", result.IATACode);

            Assert.Equal("Lisboa", result.City);

            Assert.Equal("Portugal", result.Country);

            Assert.Equal(
                "Aeroporto de Teste",
                result.Name);

            Assert.Equal(25.00m, result.DefaultFee);

            Assert.False(result.WasDeleted);

            // =============================================
            // ASSERT - VALIDAÇÃO DA AUDITORIA
            // =============================================

            // Confirma que a criação do aeroporto
            // produziu um registo de auditoria.

            var auditExists =
                await readContext.AuditLogs.AnyAsync(a =>
                    a.Category == nameof(Airport) &&
                    a.Action == "Create" &&
                    a.NewValue != null &&
                    a.NewValue.Contains("XQZ"));

            Assert.True(
                auditExists,
                "O registo de auditoria do aeroporto não foi encontrado.");

            // CLEANUP
            // Os contextos são libertados automaticamente.
            // O container será eliminado pela Fixture
            // quando todos os testes terminarem.
        }


        // =================================================
        // MÉTODO AUXILIAR - GESTÃO DAS MIGRATIONS
        // =================================================

        /// <summary>
        /// Aplica sequencialmente os dois conjuntos
        /// de migrations do SQL Server do LisAeroGest.
        /// </summary>
        /// <remarks>
        /// Primeiro aplica as cinco migrations iniciais
        /// associadas ao DataContext.
        ///
        /// Depois aplica as duas migrations associadas
        /// ao DataContextSqlServer.
        ///
        /// Esta ordem respeita as dependências
        /// existentes entre as tabelas.
        /// </remarks>
        /// <param name="connectionString">
        /// String de ligação à base de dados exclusiva
        /// do teste.
        /// </param>
        /// <returns>
        /// Uma tarefa assíncrona que representa
        /// a preparação da estrutura da base de dados.
        /// </returns>
        private static async Task ApplyAllMigrationsAsync(
            string connectionString)
        {
            // =============================================
            // ETAPA 1 - MIGRATIONS INICIAIS
            // =============================================

            // Configura o contexto original.

            var initialOptions =
                new DbContextOptionsBuilder<DataContext>()
                    .UseSqlServer(connectionString)
                    .Options;

            await using (var initialContext =
                new DataContext(
                    initialOptions,
                    new HttpContextAccessor()))
            {
                // Aplica as cinco migrations iniciais.

                await initialContext.Database.MigrateAsync();

                // Confirma que não existem migrations
                // pendentes neste contexto.

                Assert.Empty(
                    await initialContext.Database
                        .GetPendingMigrationsAsync());

                var initialApplied =
                    await initialContext.Database
                        .GetAppliedMigrationsAsync();

                // Confirma a aplicação da migration inicial.

                Assert.Contains(
                    "20260826210656_InitialCreate",
                    initialApplied);
            }

            // =============================================
            // ETAPA 2 - MIGRATIONS POSTERIORES
            // =============================================

            // Configura o contexto especializado.

            var sqlServerOptions =
                new DbContextOptionsBuilder<DataContextSqlServer>()
                    .UseSqlServer(connectionString)
                    .Options;

            await using var sqlServerContext =
                new DataContextSqlServer(sqlServerOptions);

            // Aplica as migrations responsáveis
            // pelas comunicações e auditoria.

            await sqlServerContext.Database.MigrateAsync();

            // Confirma que não existem migrations pendentes.

            Assert.Empty(
                await sqlServerContext.Database
                    .GetPendingMigrationsAsync());

            // =============================================
            // ETAPA 3 - VALIDAÇÃO DO HISTÓRICO
            // =============================================

            // Obtém o histórico das migrations aplicadas.

            var appliedMigrations =
                await sqlServerContext.Database
                    .GetAppliedMigrationsAsync();

            // Define todas as migrations esperadas.

            var expectedMigrations = new[]
            {
                "20260826210656_InitialCreate",
                "20260903210637_Verification",
                "20260911094102_PassengerPhone",
                "20260913135240_AddTicketDownloadToken",
                "20260917205343_AddBoardingPassAuditFields",
                "20260926195937_AddFlightCommunicationsSqlServer",
                "20260926230646_AddAuditLogsSqlServer"
            };

            // Verifica individualmente as sete migrations.

            foreach (var migration in expectedMigrations)
            {
                Assert.Contains(
                    migration,
                    appliedMigrations);
            }
        }
    }
}
