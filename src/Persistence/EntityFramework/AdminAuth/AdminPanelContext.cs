// <copyright file="AdminPanelContext.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.Economy;

/// <summary>
/// The context which holds the users of the admin panel.
/// </summary>
/// <remarks>
/// It uses an own schema, an own migration history and an own set of migrations.
/// That's on purpose: The admin panel needs its users before the game database exists,
/// because it's the tool which creates the game database in the first place.
/// None of the game server database roles (account, config, guild, friend) gets access
/// to this schema, so a game server process can't read or overwrite an admin password hash.
/// </remarks>
public class AdminPanelContext : DbContext
{
    /// <summary>
    /// Gets or sets the admin panel users.
    /// </summary>
    public DbSet<AdminUser> AdminUsers { get; set; } = null!;

    /// <summary>
    /// Gets or sets the API keys of the public API.
    /// </summary>
    public DbSet<ApiKey> ApiKeys { get; set; } = null!;

    /// <summary>Gets or sets the administrative audit trail.</summary>
    public DbSet<AdminAuditEntry> AdminAuditEntries { get; set; } = null!;

    /// <summary>Gets or sets the deliveries of the compensation campaigns.</summary>
    public DbSet<CompensationDelivery> CompensationDeliveries { get; set; } = null!;

    /// <summary>Gets or sets the daily samples of the economy.</summary>
    public DbSet<EconomySample> EconomySamples { get; set; } = null!;

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);
        this.Configure(optionsBuilder);

        // The migration history of this context lives in its own schema, so it doesn't
        // interfere with the migrations of the game database.
        optionsBuilder.UseNpgsql(
            ConnectionConfigurator.GetConnectionString<AdminPanelContext>(),
            options => options.MigrationsHistoryTable(HistoryRepository.DefaultTableName, SchemaNames.AdminPanel));
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaNames.AdminPanel);
        modelBuilder.Entity<AdminUser>(entity =>
        {
            entity.ToTable(nameof(AdminUser), SchemaNames.AdminPanel);
            entity.HasKey(u => u.Id);
            entity.Property(u => u.LoginName).IsRequired().HasMaxLength(100);
            entity.Property(u => u.NormalizedLoginName).IsRequired().HasMaxLength(100);
            entity.HasIndex(u => u.NormalizedLoginName).IsUnique();
            entity.Property(u => u.PasswordHash).IsRequired();
            entity.Property(u => u.SecurityStamp).IsRequired();
            entity.Property(u => u.Roles).IsRequired().HasMaxLength(200);
        });

        modelBuilder.Entity<ApiKey>(entity =>
        {
            entity.ToTable(nameof(ApiKey), SchemaNames.AdminPanel);
            entity.HasKey(k => k.Id);
            entity.Property(k => k.Name).IsRequired().HasMaxLength(100);
            entity.Property(k => k.KeyHash).IsRequired().HasMaxLength(100);
            entity.HasIndex(k => k.KeyHash).IsUnique();
            entity.Property(k => k.KeyPrefix).IsRequired().HasMaxLength(16);
            entity.Property(k => k.Roles).IsRequired().HasMaxLength(200);
            entity.Property(k => k.AllowedToolGroups).IsRequired().HasMaxLength(1000).HasDefaultValue(string.Empty);
            entity.HasIndex(k => k.OwnerUserId);
        });

        modelBuilder.Entity<AdminAuditEntry>(entity =>
        {
            entity.ToTable(nameof(AdminAuditEntry), SchemaNames.AdminPanel);
            entity.HasKey(e => e.Id);
            entity.Property(e => e.PrincipalId).IsRequired().HasMaxLength(200);
            entity.Property(e => e.PrincipalName).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Frontend).IsRequired().HasMaxLength(16);
            entity.Property(e => e.Operation).IsRequired().HasMaxLength(100);
            entity.Property(e => e.ArgumentsJson).IsRequired().HasMaxLength(16384);
            entity.Property(e => e.ResultJson).IsRequired().HasMaxLength(16384);
            entity.Property(e => e.Outcome).IsRequired().HasMaxLength(32);
            entity.HasIndex(e => new { e.StartedAt, e.Id });
        });

        modelBuilder.Entity<CompensationDelivery>(entity =>
        {
            entity.ToTable(nameof(CompensationDelivery), SchemaNames.AdminPanel);
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Campaign).IsRequired().HasMaxLength(100);
            entity.Property(d => d.CampaignKey).IsRequired().HasMaxLength(100);
            entity.Property(d => d.RecipientName).IsRequired().HasMaxLength(20);
            entity.Property(d => d.GiftJson).IsRequired().HasMaxLength(2000);
            entity.Property(d => d.SentBy).IsRequired().HasMaxLength(200);
            entity.Property(d => d.Outcome).HasConversion<string>().IsRequired().HasMaxLength(16);
            entity.Property(d => d.Message).HasMaxLength(500);
            entity.HasIndex(d => new { d.CampaignKey, d.RecipientId }).IsUnique();
        });

        modelBuilder.Entity<EconomySample>(entity =>
        {
            entity.ToTable(nameof(EconomySample), SchemaNames.AdminPanel);
            entity.HasKey(s => s.Date);
            entity.Property(s => s.JewelsJson).IsRequired().HasMaxLength(4000);
        });

        // The applications, authorizations and tokens of the OAuth authorization server,
        // which lets hosted AI agents connect to the MCP endpoint on behalf of an admin user.
        modelBuilder.UseOpenIddict();
    }
}
