// <copyright file="ApiKeyOwnershipTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.AdminAuth;

using Moq;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Tests.Dashboard;

/// <summary>
/// Tests the expiration and the ownership of API keys.
/// </summary>
[TestFixture]
public sealed class ApiKeyOwnershipTests
{
    private const string PresentedKey = "omu_key-for-the-ownership-tests";

    private InMemoryApiKeyRepository _keys = null!;
    private InMemoryAdminUserRepository _users = null!;
    private ManualTimeProvider _time = null!;

    /// <summary>
    /// Sets up empty repositories.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._keys = new InMemoryApiKeyRepository();
        this._users = new InMemoryAdminUserRepository();
        this._time = new ManualTimeProvider();
    }

    /// <summary>
    /// Tests that a key works until its expiration date, and not afterwards.
    /// </summary>
    [Test]
    public async Task ExpiredKeyIsRejectedAsync()
    {
        await this.AddKeyAsync(AdminRoles.Viewer, expiresAt: this._time.UtcNow.UtcDateTime.AddDays(1)).ConfigureAwait(false);
        var registry = this.CreateRegistry();

        Assert.That(await registry.FindAsync(PresentedKey).ConfigureAwait(false), Is.Not.Null);

        this._time.UtcNow = this._time.UtcNow.AddDays(1);
        Assert.That(await registry.FindAsync(PresentedKey).ConfigureAwait(false), Is.Null);
    }

    /// <summary>
    /// Tests that the roles of an owned key are capped at the roles of its owner, and that the
    /// audit history names the owner.
    /// </summary>
    [Test]
    public async Task OwnedKeyIsCappedAtTheRolesOfItsOwnerAsync()
    {
        var owner = await this.AddUserAsync("alice", AdminRoles.Operator).ConfigureAwait(false);
        await this.AddKeyAsync(AdminRoles.Administrator, ownerUserId: owner.Id).ConfigureAwait(false);

        var client = await this.CreateRegistry().FindAsync(PresentedKey).ConfigureAwait(false);

        Assert.That(client, Is.Not.Null);
        Assert.That(client!.Roles, Is.EquivalentTo(new[] { AdminRoles.Viewer, AdminRoles.Operator }));
        Assert.That(client.Name, Is.EqualTo("agent (alice)"));
    }

    /// <summary>
    /// Tests that a key stops working when its owner is disabled or deleted.
    /// </summary>
    [Test]
    public async Task OwnedKeyStopsWithItsOwnerAsync()
    {
        var owner = await this.AddUserAsync("alice", AdminRoles.Administrator).ConfigureAwait(false);
        await this.AddKeyAsync(AdminRoles.Viewer, ownerUserId: owner.Id).ConfigureAwait(false);
        var registry = this.CreateRegistry();
        Assert.That(await registry.FindAsync(PresentedKey).ConfigureAwait(false), Is.Not.Null);

        owner.IsDisabled = true;
        await this._users.UpdateAsync(owner).ConfigureAwait(false);
        Assert.That(await registry.FindAsync(PresentedKey).ConfigureAwait(false), Is.Null);

        owner.IsDisabled = false;
        await this._users.UpdateAsync(owner).ConfigureAwait(false);
        Assert.That(await registry.FindAsync(PresentedKey).ConfigureAwait(false), Is.Not.Null);

        await this._users.DeleteAsync(owner).ConfigureAwait(false);
        Assert.That(await registry.FindAsync(PresentedKey).ConfigureAwait(false), Is.Null);
    }

    /// <summary>
    /// Tests that a new key expires after 90 days by default and belongs to the entered owner.
    /// </summary>
    [Test]
    public async Task NewKeyExpiresAndBelongsToItsOwnerAsync()
    {
        var owner = await this.AddUserAsync("alice", AdminRoles.Administrator).ConfigureAwait(false);
        var service = this.CreateService(new ScriptedModalService(
            item => WebsiteKeyManagementTests.SetProperty(item, "Name", "agent", "OwnerLoginName", "Alice")));

        Assert.That(await service.CreateNewInModalDialogAsync().ConfigureAwait(false), Is.Not.Null);

        var stored = (await this._keys.GetAllAsync().ConfigureAwait(false)).Single();
        Assert.That(stored.ExpiresAt, Is.EqualTo(this._time.UtcNow.UtcDateTime.AddDays(90)));
        Assert.That(stored.OwnerUserId, Is.EqualTo(owner.Id));
    }

    /// <summary>
    /// Tests that a key without expiration can still be created deliberately.
    /// </summary>
    [Test]
    public async Task NewKeyWithoutExpirationAsync()
    {
        await this.AddUserAsync("alice", AdminRoles.Administrator).ConfigureAwait(false);
        var service = this.CreateService(new ScriptedModalService(
            item => WebsiteKeyManagementTests.SetProperty(item, "Name", "launcher", "ValidForDays", 0)));

        Assert.That(await service.CreateNewInModalDialogAsync().ConfigureAwait(false), Is.Not.Null);

        var stored = (await this._keys.GetAllAsync().ConfigureAwait(false)).Single();
        Assert.That(stored.ExpiresAt, Is.Null);
        Assert.That(stored.OwnerUserId, Is.Null);
    }

    /// <summary>
    /// Tests that no key is created for an owner who doesn't exist, or who doesn't have the role
    /// of the key - such a key would silently have fewer rights than it shows.
    /// </summary>
    /// <param name="ownerLoginName">The entered owner.</param>
    [TestCase("nobody")]
    [TestCase("viewer")]
    public async Task NoKeyForAnUnsuitableOwnerAsync(string ownerLoginName)
    {
        await this.AddUserAsync("viewer", AdminRoles.Viewer).ConfigureAwait(false);
        var toasts = new Mock<IToastService>();
        var service = this.CreateService(
            new ScriptedModalService(item => WebsiteKeyManagementTests.SetProperty(item, "Name", "agent", "Role", ApiKeyRole.Operator, "OwnerLoginName", ownerLoginName)),
            toasts.Object);

        Assert.That(await service.CreateNewInModalDialogAsync().ConfigureAwait(false), Is.Null);
        Assert.That(await this._keys.GetAllAsync().ConfigureAwait(false), Is.Empty);
        toasts.Verify(toast => toast.ShowError(It.IsAny<string>(), It.IsAny<string?>()), Times.Once);
    }

    private ApiKeyRegistry CreateRegistry() => new(this._keys, this._users, this._time);

    private ApiKeyManagementService CreateService(ScriptedModalService modals, IToastService? toasts = null)
        => new(this._keys, this._users, this._time, modals, toasts ?? Mock.Of<IToastService>(), AdminPanelSetupModeTests.CreateSetupMode(this._users, this._keys));

    private async Task<AdminUser> AddUserAsync(string loginName, string roles)
    {
        var user = AdminPanelSetupModeTests.CreateUser(loginName);
        user.Roles = roles;
        await this._users.AddAsync(user).ConfigureAwait(false);
        return user;
    }

    private async Task AddKeyAsync(string roles, DateTime? expiresAt = null, Guid? ownerUserId = null)
    {
        await this._keys.AddAsync(new ApiKey
        {
            Id = Guid.NewGuid(),
            Name = "agent",
            KeyHash = ApiKeyGenerator.Hash(PresentedKey),
            Roles = roles,
            ExpiresAt = expiresAt,
            OwnerUserId = ownerUserId,
        }).ConfigureAwait(false);
    }
}
