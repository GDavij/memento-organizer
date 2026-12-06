using MementoOrganizer.Domain.Entities;
using MementoOrganizer.Domain.Models.Data;
using MementoOrganizer.Domain.Models.Requests.Users;
using MementoOrganizer.Domain.Providers;
using MementoOrganizer.Domain.Repositories;
using MementoOrganizer.Domain.Services;
using MementoOrganizer.Domain.Services.Interfaces;
using MementoOrganizer.Infrastructure.Providers;
using MongoDB.Bson;
using NSubstitute;
using Shouldly;

namespace MementoOrganizer.Tests.Unit;

public sealed class UserServiceTests
{
    private readonly IIdentityProvider<ObjectId> _identity = new MongoIdentityProvider();
    private readonly ISecurityService _security = new SecurityService();
    private readonly IUsersRepository<ObjectId> _users = Substitute.For<IUsersRepository<ObjectId>>();
    private readonly INotesRepository<ObjectId> _notes = Substitute.For<INotesRepository<ObjectId>>();

    private UserService CreateSut() => new(_identity, _security, _users, _notes);

    private User<ObjectId> StoredUser(string email, string passphrase, bool isAdmin = false)
    {
        var issued = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        return new User<ObjectId>(_identity, email, _security.DerivePassphrase(passphrase, issued.ToString()), issued, "encryption-key", isAdmin);
    }

    [Fact]
    public async Task LoginUser_ShouldReturnTokenForThatUser_WhenPassphraseMatches()
    {
        // Arrange
        var user = StoredUser("person@example.com", "0123456789abcdef");
        _users.FindUserByEmail("person@example.com").Returns(user);

        // Act
        var token = await CreateSut().LoginUser(new LoginUserRequest { Email = "person@example.com", Passphrase = "0123456789abcdef" });

        // Assert
        var parsed = _security.TryParseToken(token, _identity);
        parsed.ShouldNotBeNull();
        parsed.Id.ShouldBe(user.Id);
    }

    [Fact]
    public async Task LoginUser_ShouldThrow_WhenPassphraseIsWrong()
    {
        // Arrange
        _users.FindUserByEmail("person@example.com").Returns(StoredUser("person@example.com", "0123456789abcdef"));

        // Act
        var act = () => CreateSut().LoginUser(new LoginUserRequest { Email = "person@example.com", Passphrase = "a different passphrase" });

        // Assert
        (await Should.ThrowAsync<Exception>(act)).Message.ShouldContain("could not be Authenticated", Case.Insensitive);
    }

    [Fact]
    public async Task CreateUser_ShouldNotInsert_WhenEmailAlreadyExists()
    {
        // Arrange
        _users.FindUserByEmail("person@example.com").Returns(StoredUser("person@example.com", "0123456789abcdef"));

        // Act
        var act = () => CreateSut().CreateUser(new CreateUserRequest { Email = "person@example.com", Passphrase = "0123456789abcdef" });

        // Assert
        await Should.ThrowAsync<Exception>(act);
        await _users.DidNotReceive().InsertUser(Arg.Any<User<ObjectId>>());
    }

    [Fact]
    public async Task DeleteTargetUser_ShouldDenyAccess_WhenCallerIsNotAdmin()
    {
        // Arrange
        var caller = StoredUser("person@example.com", "0123456789abcdef");
        _users.FindUserById(caller.Id).Returns(caller);
        var token = _security.GenerateToken(caller.Id, caller.Passphrase);

        // Act
        var act = () => CreateSut().DeleteTargetUser(token, ObjectId.GenerateNewId().ToString());

        // Assert
        (await Should.ThrowAsync<Exception>(act)).Message.ShouldBe("Access Denied");
        await _users.DidNotReceive().DeleteUserById(Arg.Any<ObjectId>());
    }

    [Fact]
    public async Task DeleteTargetUser_ShouldRefuse_WhenCallerTargetsThemself()
    {
        // Arrange
        var admin = StoredUser("admin@example.com", "0123456789abcdef", isAdmin: true);
        _users.FindUserById(admin.Id).Returns(admin);
        var token = _security.GenerateToken(admin.Id, admin.Passphrase);

        // Act
        var act = () => CreateSut().DeleteTargetUser(token, admin.Id.ToString());

        // Assert
        (await Should.ThrowAsync<Exception>(act)).Message.ShouldBe("Could not delete yourself");
    }

    [Fact]
    public async Task FindUser_ShouldThrow_WhenTokenPassphraseDoesNotMatchStoredUser()
    {
        // Arrange
        var user = StoredUser("person@example.com", "0123456789abcdef");
        _users.FindUserById(user.Id).Returns(user);
        var forged = _security.GenerateToken(user.Id, "not-the-stored-passphrase");

        // Act
        var act = () => CreateSut().FindUser(forged);

        // Assert
        await Should.ThrowAsync<Exception>(act);
    }
}
