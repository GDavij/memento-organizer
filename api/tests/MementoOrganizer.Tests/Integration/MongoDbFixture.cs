using MementoOrganizer.Domain.Connections;
using MongoDB.Driver;
using Testcontainers.MongoDb;

namespace MementoOrganizer.Tests.Integration;

public sealed class MongoDbFixture : IAsyncLifetime
{
    public const string MongoImage =
        "mongo:8.0@sha256:9441accde1ef1963cd2c03f8b375d0e68fd0eec1ee087fb5735a4a688023e4f4";

    private readonly MongoDbContainer _container = new MongoDbBuilder(MongoImage).Build();

    public string ConnectionString => _container.GetConnectionString();

    public IDatabaseConnection<IMongoDatabase> CreateDatabaseConnection(string? databaseName = null)
        => new TestMongoDatabaseConnection(ConnectionString, databaseName ?? $"memento_test_{Guid.NewGuid():N}");

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    private sealed class TestMongoDatabaseConnection(string connectionString, string databaseName)
        : IDatabaseConnection<IMongoDatabase>
    {
        public IMongoDatabase Resolve()
        {
            var client = new MongoClient(connectionString);
            return client.GetDatabase(databaseName);
        }
    }
}

[CollectionDefinition(Name)]
public sealed class MongoIntegrationCollection : ICollectionFixture<MongoDbFixture>
{
    public const string Name = "MongoIntegration";
}
