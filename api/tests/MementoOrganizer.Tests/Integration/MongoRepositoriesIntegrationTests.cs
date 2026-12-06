using MementoOrganizer.Domain.Entities;
using MementoOrganizer.Domain.Models.Requests.Notes;
using MementoOrganizer.Domain.Models.Requests.Users;
using MementoOrganizer.Domain.Providers;
using MementoOrganizer.Domain.Services;
using MementoOrganizer.Domain.Services.Interfaces;
using MementoOrganizer.Infrastructure.Providers;
using MementoOrganizer.Infrastructure.Repositories.Mongo;
using MongoDB.Bson;
using Shouldly;

namespace MementoOrganizer.Tests.Integration;

[Collection(MongoIntegrationCollection.Name)]
[Trait("Category", "Integration")]
public sealed class MongoRepositoriesIntegrationTests(MongoDbFixture fixture)
{
    private readonly IIdentityProvider<ObjectId> _identity = new MongoIdentityProvider();
    private readonly ISecurityService _security = new SecurityService();

    [Fact]
    public async Task MongoUsersRepository_ShouldPersistFindReplaceAndDeleteUser()
    {
        // Arrange
        var db = fixture.CreateDatabaseConnection();
        var repo = new MongoUsersRepository(db);
        var issued = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var user = new User<ObjectId>(
            _identity,
            "user@example.com",
            _security.DerivePassphrase("0123456789abcdef", issued.ToString()),
            issued,
            "aes-key-material",
            isAdmin: false);

        // Act & Assert - Insert & Find
        await repo.InsertUser(user);
        (await repo.ExistsAnyAdmin()).ShouldBeFalse();

        var byEmail = await repo.FindUserByEmail("user@example.com");
        byEmail.ShouldNotBeNull();
        byEmail.Id.ShouldBe(user.Id);

        var byId = await repo.FindUserById(user.Id);
        byId.ShouldNotBeNull();
        byId.Email.ShouldBe("user@example.com");

        // Act & Assert - Replace
        user.Email = "updated@example.com";
        (await repo.ReplaceUser(user.Id, user)).ShouldBeTrue();
        (await repo.FindUserByEmail("updated@example.com")).ShouldNotBeNull();

        // Act & Assert - Delete
        (await repo.DeleteUserById(user.Id)).ShouldBeTrue();
        (await repo.FindUserById(user.Id)).ShouldBeNull();
    }

    [Fact]
    public async Task MongoNotesRepository_ShouldEnforceOwnerIsolationAndCrud()
    {
        // Arrange
        var db = fixture.CreateDatabaseConnection();
        var repo = new MongoNotesRepository(db);
        var ownerA = _identity.GenerateNewId();
        var ownerB = _identity.GenerateNewId();
        var now = DateTime.UtcNow;

        var noteA = new Note<ObjectId>(_identity, ownerA, "Note A", "Desc A", "Secret A", now);
        var noteB = new Note<ObjectId>(_identity, ownerB, "Note B", "Desc B", "Secret B", now);

        await repo.InsertNote(noteA);
        await repo.InsertNote(noteB);

        // Act & Assert - Isolation
        (await repo.FindNoteById(noteA.Id, ownerB)).ShouldBeNull();
        var ownerANotes = await repo.FindAllNotesByOwner(ownerA);
        ownerANotes.Count.ShouldBe(1);
        ownerANotes[0].Id.ShouldBe(noteA.Id);

        // Act & Assert - Update & Delete
        noteA.Name = "Note A Updated";
        (await repo.ReplaceNoteById(noteA.Id, ownerA, noteA)).ShouldBeTrue();
        var fetched = await repo.FindNoteById(noteA.Id, ownerA);
        fetched.ShouldNotBeNull();
        fetched.Name.ShouldBe("Note A Updated");

        (await repo.DeleteNotesByOwner(ownerA)).ShouldBeTrue();
        (await repo.FindAllNotesByOwner(ownerA)).ShouldBeEmpty();
        (await repo.FindAllNotesByOwner(ownerB)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task MongoKanbansRepository_ShouldPersistKanbanAndFindTasksByOwner()
    {
        // Arrange
        var db = fixture.CreateDatabaseConnection();
        var repo = new MongoKanbansRepository(db);
        var owner = _identity.GenerateNewId();
        var otherOwner = _identity.GenerateNewId();
        var now = DateTime.UtcNow;

        var column = new KanbanColumn<ObjectId>(_identity, owner, "Todo", 0, now);
        var kanban = new Kanban<ObjectId>(_identity, owner, "Board", "Main board", [column], now);
        var task = new KanbanTask<ObjectId>(_identity, owner, "Task 1", "Details", column.Id, now);
        kanban.Tasks.Add(task);

        // Act
        await repo.InsertKanban(kanban);

        // Assert
        (await repo.FindKanbanById(kanban.Id, otherOwner)).ShouldBeNull();
        var found = await repo.FindKanbanById(kanban.Id, owner);
        found.ShouldNotBeNull();
        found.Columns.Count.ShouldBe(1);
        found.Tasks.Count.ShouldBe(1);

        var foundTask = await repo.FindKanbanTaskById(task.Id, owner);
        foundTask.ShouldNotBeNull();
        foundTask.Name.ShouldBe("Task 1");

        (await repo.DeleteKanbanById(kanban.Id, owner)).ShouldBeTrue();
        (await repo.FindKanbansByOwner(owner)).ShouldBeEmpty();
    }

    [Fact]
    public async Task UserAndNoteServices_ShouldEncryptAndDecryptNotesThroughMongoDb()
    {
        // Arrange
        var db = fixture.CreateDatabaseConnection();
        var usersRepo = new MongoUsersRepository(db);
        var notesRepo = new MongoNotesRepository(db);
        var userService = new UserService(_identity, _security, usersRepo, notesRepo);
        var noteService = new NoteService(_identity, _security, notesRepo, usersRepo);

        var passphrase = "0123456789abcdef";
        await userService.CreateUser(new CreateUserRequest
        {
            Email = "e2e@example.com",
            Passphrase = passphrase,
        });

        var token = await userService.LoginUser(new LoginUserRequest
        {
            Email = "e2e@example.com",
            Passphrase = passphrase,
        });

        // Act
        var noteId = await noteService.CreateNote(token, new CreateNoteRequest
        {
            Name = "Encrypted Note",
            Description = "Top secret",
        });

        await noteService.UpdateNote(token, noteId, new UpdateNoteRequest
        {
            Name = "Encrypted Note",
            Description = "Top secret",
            Content = "Plaintext content to encrypt",
        });

        var rawStored = await notesRepo.FindNoteById(_identity.ParseIdFromString(noteId), _security.TryParseToken(token, _identity)!.Id);
        var decrypted = await noteService.GetNote(token, noteId);

        // Assert
        rawStored.ShouldNotBeNull();
        rawStored.Content.ShouldNotBe("Plaintext content to encrypt");
        decrypted.Content.ShouldBe("Plaintext content to encrypt");
    }
}
