using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wayd.Common.Application.Identity.Elevation;
using Wayd.Common.Domain.Employees;
using Wayd.Infrastructure.Auth.Bootstrap;
using Wayd.Infrastructure.Persistence.Extensions;

namespace Wayd.Infrastructure.Persistence.Configuration;

public class ApplicationUserConfig : IEntityTypeConfiguration<ApplicationUser>
{
    /// <summary>Stores <see cref="HomeLayoutColumn"/> by its code, as the API carries it, so a member is never renamed.</summary>
    private static readonly JsonSerializerOptions HomeLayoutJsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("Users", SchemaNames.Identity);

        builder.HasIndex(u => u.Id)
            .IncludeProperties(e => new { e.UserName, e.EmployeeId, e.Email, e.FirstName, e.LastName });

        // One user per employee. Fine-grained authorization (PPM role assignments, roadmap manager
        // visibility, team membership) is keyed on EmployeeId, so two users sharing one employee both
        // inherit that employee's access — the link is an authorization edge, not a display field.
        // Filtered because the link is optional and NULL is the norm (service accounts, admins, and
        // external users legitimately have none); SQL Server would otherwise treat multiple NULLs as
        // duplicates.
        builder.HasIndex(u => u.EmployeeId)
            .IsUnique()
            .WhereNotNull("EmployeeId")
            .HasDatabaseName("UX_Users_EmployeeId");

        builder.Property(u => u.FirstName).HasMaxLength(100);
        builder.Property(u => u.LastName).HasMaxLength(100);
        builder.Property(u => u.PhoneNumber).HasMaxLength(20);

        builder.Property(u => u.LastActivityAt);

        builder.Property(u => u.LoginProvider).HasMaxLength(50).IsRequired();

        builder.Property(u => u.PendingMigrationTenantId).HasMaxLength(100);

        builder.Property(u => u.PendingMigrationStagedAt);

        builder.Property(u => u.PendingMigrationProviderId).HasMaxLength(50);
        builder.Property(u => u.PendingProviderMigrationStagedAt);

        builder.Property(u => u.MustChangePassword).HasDefaultValue(false);

        builder.OwnsOne(u => u.Preferences, prefs =>
        {
            prefs.ToJson();
            prefs.Property(p => p.Tours)
                 .HasConversion(
                     v => JsonSerializer.Serialize(v, JsonSerializerOptions.Default),
                     v => JsonSerializer.Deserialize<Dictionary<string, bool>>(v, JsonSerializerOptions.Default)
                           ?? new Dictionary<string, bool>()
                 );
            prefs.Property(p => p.ThemeConfig)
                 .HasConversion(
                     v => v == null ? null : JsonSerializer.Serialize(v, JsonSerializerOptions.Default),
                     v => v == null ? null : JsonSerializer.Deserialize<UserThemeConfig>(v, JsonSerializerOptions.Default)
                 );
            prefs.Property(p => p.HomeLayout)
                 .HasConversion(
                     v => v == null ? null : JsonSerializer.Serialize(v, HomeLayoutJsonOptions),
                     v => v == null ? null : JsonSerializer.Deserialize<UserHomeLayout>(v, HomeLayoutJsonOptions)
                 );
        });

        // Relationships
        builder.HasOne(e => e.Employee).WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.NoAction);

        // Configure many-to-many relationship with roles
        builder.HasMany(u => u.UserRoles)
            .WithOne()
            .HasForeignKey(ur => ur.UserId)
            .IsRequired();
    }
}

public class UserIdentityConfig : IEntityTypeConfiguration<UserIdentity>
{
    public void Configure(EntityTypeBuilder<UserIdentity> builder)
    {
        builder.ToTable("UserIdentities", SchemaNames.Identity);

        builder.HasKey(ui => ui.Id);
        builder.Property(ui => ui.Id).ValueGeneratedNever();

        builder.Property(ui => ui.UserId).HasMaxLength(450).IsRequired();
        builder.Property(ui => ui.Provider).HasMaxLength(50).IsRequired();
        builder.Property(ui => ui.ProviderTenantId).HasMaxLength(100);
        builder.Property(ui => ui.ProviderSubject).HasMaxLength(256).IsRequired();
        builder.Property(ui => ui.IsActive).IsRequired();
        builder.Property(ui => ui.LinkedAt).IsRequired();
        builder.Property(ui => ui.UnlinkedAt);
        builder.Property(ui => ui.UnlinkReason).HasMaxLength(50);

        // One active identity per (provider, tenant, subject). Filtered to active rows so inactive ones don't
        // collide; a NULL tenant (Wayd, GenericOidc) compares equal to another, so it is unique too.
        builder.HasIndex(ui => new { ui.Provider, ui.ProviderTenantId, ui.ProviderSubject })
            .IsUnique()
            .WhereActive()
            .HasDatabaseName("UX_UserIdentities_Provider_Tenant_Subject_Active");

        builder.HasIndex(ui => ui.UserId)
            .HasDatabaseName("IX_UserIdentities_UserId");

        builder.HasOne(ui => ui.User)
            .WithMany(u => u.Identities)
            .HasForeignKey(ui => ui.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class UserRefreshTokenConfig : IEntityTypeConfiguration<UserRefreshToken>
{
    public void Configure(EntityTypeBuilder<UserRefreshToken> builder)
    {
        builder.ToTable("UserRefreshTokens", SchemaNames.Identity);

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.UserId).HasMaxLength(450).IsRequired();

        // {salt}:{hash} is ~70 chars; 256 leaves room without inviting a plaintext token.
        builder.Property(t => t.TokenHash).HasMaxLength(256).IsRequired();
        builder.Property(t => t.ExpiresAt).IsRequired();

        builder.Property(t => t.PreviousTokenHash).HasMaxLength(256);
        builder.Property(t => t.PreviousTokenExpiresAt);

        // A 128-bit fingerprint, base64url: 22 characters.
        builder.Property(t => t.CredentialVersion).HasMaxLength(32);
        builder.Property(t => t.Version).IsRowVersion();
        builder.Property(t => t.RotatedFromIpAddress).HasMaxLength(45);

        builder.Property(t => t.DeviceLabel).HasMaxLength(200);

        // 45 covers IPv6 including an IPv4-mapped form.
        builder.Property(t => t.IpAddress).HasMaxLength(45);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.LastUsedAt).IsRequired();
        builder.Property(t => t.RevokedAt);
        builder.Property(t => t.RevokedReason).HasMaxLength(50);

        builder.Ignore(t => t.IsActive);

        // Refresh resolves the user from the access token, then verifies the presented
        // token against this user's rows one at a time — the salt is per-hash, so there is
        // no equality lookup to index. Filtered to live rows because revoked ones
        // accumulate and are only read when explaining a failure.
        builder.HasIndex(t => t.UserId)
            .WhereNull("RevokedAt")
            .HasDatabaseName("IX_UserRefreshTokens_UserId_Active");

        builder.HasOne(t => t.User)
            .WithMany(u => u.RefreshTokens)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // A Client ID Metadata Document URL; 2048 matches what browsers and proxies reliably carry.
        builder.Property(t => t.ClientId).HasMaxLength(2048);
        builder.Property(t => t.Scope).HasConversion<string>().HasMaxLength(16);
    }
}

/// <summary>Maps <see cref="AccessElevation"/>: at most one row per user, keyed by the user.</summary>
public class AccessElevationConfig : IEntityTypeConfiguration<AccessElevation>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AccessElevation> builder)
    {
        builder.ToTable("AccessElevations", SchemaNames.Identity);

        builder.HasKey(e => e.UserId);
        builder.Property(e => e.UserId).HasMaxLength(450);

        builder.PrimitiveCollection(e => e.Areas)
            .HasMaxLength(256)
            .IsRequired()
            .ElementType(e => e.HasConversion<string>());

        builder.Property(e => e.Reason).HasMaxLength(StartElevationCommand.MaxReasonLength).IsRequired();
        builder.Property(e => e.StartedAt).IsRequired();
        builder.Property(e => e.EndsAt).IsRequired();
        builder.Property(e => e.Version).IsRowVersion();

        builder.HasIndex(e => e.EndsAt);

        builder.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<AccessElevation>(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>Maps <see cref="OAuthAuthorization"/>: one row per OAuth authorization request.</summary>
public class OAuthAuthorizationConfig : IEntityTypeConfiguration<OAuthAuthorization>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<OAuthAuthorization> builder)
    {
        builder.ToTable("OAuthAuthorizations", SchemaNames.Identity);

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        // Hex SHA-256 of a 256-bit random value, so unsalted and looked up by equality.
        builder.Property(a => a.RequestHandleHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.HasIndex(a => a.RequestHandleHash).IsUnique();

        builder.Property(a => a.ClientId).HasMaxLength(2048).IsRequired();
        builder.Property(a => a.ClientName).HasMaxLength(200).IsRequired();
        builder.Property(a => a.RedirectUri).HasMaxLength(2048).IsRequired();
        builder.Property(a => a.CodeChallenge).HasMaxLength(43).IsFixedLength().IsRequired();
        builder.Property(a => a.Resource).HasMaxLength(2048).IsRequired();
        builder.Property(a => a.Scope).HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.State).HasMaxLength(1024).IsRequired();
        builder.Property(a => a.Issuer).HasMaxLength(2048).IsRequired();

        // A concurrency token, so two decisions or two redemptions racing on one row cannot both succeed.
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsRequired().IsConcurrencyToken();

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.ExpiresAt).IsRequired();
        builder.Property(a => a.UserId).HasMaxLength(450);

        builder.Property(a => a.CodeHash).HasMaxLength(64).IsFixedLength();
        builder.HasIndex(a => a.CodeHash).IsUnique().WhereNotNull(nameof(OAuthAuthorization.CodeHash));

        // Expired rows are purged by age.
        builder.HasIndex(a => a.ExpiresAt);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>Maps <see cref="BootstrapToken"/>: the generated first-run setup token, at most one row.</summary>
public class BootstrapTokenConfig : IEntityTypeConfiguration<BootstrapToken>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<BootstrapToken> builder)
    {
        // The check keeps it to one row, so instances racing to issue a token collide on the key instead of each
        // storing their own.
        builder.ToTable("BootstrapTokens", SchemaNames.Identity, t =>
            t.HasCheckConstraint("CK_BootstrapTokens_SingleRow", $"[Id] = {BootstrapToken.SingletonId}"));

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        // Hex SHA-256 of a 256-bit random value.
        builder.Property(t => t.TokenHash).HasMaxLength(64).IsFixedLength().IsRequired();

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.ExpiresAt).IsRequired();
    }
}

public class ApplicationRoleConfig : IEntityTypeConfiguration<ApplicationRole>
{
    public void Configure(EntityTypeBuilder<ApplicationRole> builder)
    {
        builder.ToTable("Roles", SchemaNames.Identity);
    }
}

public class ApplicationRoleClaimConfig : IEntityTypeConfiguration<ApplicationRoleClaim>
{
    public void Configure(EntityTypeBuilder<ApplicationRoleClaim> builder) =>
        builder
            .ToTable("RoleClaims", SchemaNames.Identity);
}

public class ApplicationUserRoleConfig : IEntityTypeConfiguration<ApplicationUserRole>
{
    public void Configure(EntityTypeBuilder<ApplicationUserRole> builder)
    {
        builder.ToTable("UserRoles", SchemaNames.Identity);

        // Configure navigation properties
        builder.HasOne<ApplicationUser>()
            .WithMany(u => u.UserRoles)
            .HasForeignKey(ur => ur.UserId)
            .IsRequired();

        builder.HasOne(ur => ur.Role)
            .WithMany(r => r.UserRoles)
            .HasForeignKey(ur => ur.RoleId)
            .IsRequired();
    }
}

public class IdentityUserClaimConfig : IEntityTypeConfiguration<IdentityUserClaim<string>>
{
    public void Configure(EntityTypeBuilder<IdentityUserClaim<string>> builder) =>
        builder
            .ToTable("UserClaims", SchemaNames.Identity);
}

public class IdentityUserLoginConfig : IEntityTypeConfiguration<IdentityUserLogin<string>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<string>> builder) =>
        builder
            .ToTable("UserLogins", SchemaNames.Identity);
}

public class IdentityUserTokenConfig : IEntityTypeConfiguration<IdentityUserToken<string>>
{
    public void Configure(EntityTypeBuilder<IdentityUserToken<string>> builder) =>
        builder
            .ToTable("UserTokens", SchemaNames.Identity);
}

public class WaydUserConfig : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToView("vw_WaydUsers", SchemaNames.Identity);

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).HasMaxLength(450);
        builder.Property(u => u.UserName).HasMaxLength(256);
        builder.Property(u => u.FirstName).HasMaxLength(100);
        builder.Property(u => u.LastName).HasMaxLength(100);
        builder.Property(u => u.DisplayName).HasMaxLength(200);
        builder.Property(u => u.Email).HasMaxLength(256);
        builder.Property(u => u.IsActive);
    }
}

public class OidcProviderConfig : IEntityTypeConfiguration<OidcProvider>
{
    public void Configure(EntityTypeBuilder<OidcProvider> builder)
    {
        builder.ToTable("OidcProviders", SchemaNames.Identity);

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.Name)
            .HasMaxLength(50)
            .IsRequired();

        // Stable provider key — must match the Provider column on UserIdentity. A
        // duplicate would let two configurations claim the same identity rows.
        builder.HasIndex(p => p.Name)
            .IsUnique()
            .HasDatabaseName("UX_OidcProviders_Name");

        builder.Property(p => p.DisplayName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(p => p.ProviderType)
            .HasConversion<string>()
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(p => p.Authority)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(p => p.ClientId)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(p => p.Audience)
            .HasMaxLength(500)
            .IsRequired();

        // Scopes and AllowedTenantIds are small string lists. JSON columns keep the
        // schema flat (no child tables), match the round-trip shape the domain expects,
        // and are queryable via OPENJSON when needed.
        builder.Property(p => p.Scopes)
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonSerializerOptions.Default),
                v => JsonSerializer.Deserialize<List<string>>(v, JsonSerializerOptions.Default) ?? new List<string>())
            .Metadata.SetValueComparer(new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<IReadOnlyList<string>>(
                (a, b) => (a ?? new List<string>()).SequenceEqual(b ?? new List<string>()),
                v => v == null ? 0 : v.Aggregate(0, (acc, s) => HashCode.Combine(acc, s)),
                v => v.ToList()));
        builder.Property(p => p.Scopes).HasMaxLength(2000);

        builder.Property(p => p.AllowedTenantIds)
            .HasConversion(
                v => v == null ? null : JsonSerializer.Serialize(v, JsonSerializerOptions.Default),
                v => string.IsNullOrEmpty(v) ? null : JsonSerializer.Deserialize<List<string>>(v, JsonSerializerOptions.Default))
            .Metadata.SetValueComparer(new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<IReadOnlyList<string>?>(
                (a, b) => (a == null && b == null) || (a != null && b != null && a.SequenceEqual(b)),
                v => v == null ? 0 : v.Aggregate(0, (acc, s) => HashCode.Combine(acc, s)),
                v => v == null ? null : v.ToList()));
        builder.Property(p => p.AllowedTenantIds).HasMaxLength(4000);

        builder.Property(p => p.ClockSkewSeconds)
            .IsRequired()
            .HasDefaultValue(60);

        builder.Property(p => p.IsEnabled)
            .IsRequired()
            .HasDefaultValue(false);

        builder.OwnsOne(p => p.RegistrationPolicy, policy =>
        {
            policy.Property(rp => rp.AllowAutoRegistration)
                .HasColumnName("AllowAutoRegistration")
                .IsRequired()
                .HasDefaultValue(false);

            policy.Property(rp => rp.RequireEmployeeRecord)
                .HasColumnName("RequireEmployeeRecord");

            policy.Property(rp => rp.DefaultRoleId)
                .HasColumnName("DefaultRoleId")
                .HasMaxLength(450);

            // Real FK to the role, with NO ACTION on delete: a role that's pinned as
            // a provider's auto-registration default cannot be deleted until the
            // provider is repointed. This is the hard guarantee that the stored
            // DefaultRoleId can never dangle; RoleService.Delete surfaces the same
            // rule as a friendly ConflictException before the constraint fires.
            policy.HasOne<ApplicationRole>()
                .WithMany()
                .HasForeignKey(rp => rp.DefaultRoleId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        builder.Navigation(p => p.RegistrationPolicy).IsRequired();
    }
}

public class PersonalAccessTokenConfig : IEntityTypeConfiguration<PersonalAccessToken>
{
    public void Configure(EntityTypeBuilder<PersonalAccessToken> builder)
    {
        builder.ToTable("PersonalAccessTokens", SchemaNames.Identity);

        builder.HasKey(p => p.Id);

        // Indexes
        builder.HasIndex(p => p.TokenHash)
            .IsUnique()
            .HasDatabaseName("IX_PersonalAccessTokens_TokenHash");

        builder.HasIndex(p => p.UserId)
            .HasDatabaseName("IX_PersonalAccessTokens_UserId");

        builder.HasIndex(p => p.ExpiresAt)
            .HasDatabaseName("IX_PersonalAccessTokens_ExpiresAt");

        builder.HasIndex(p => new { p.UserId, p.RevokedAt })
            .HasDatabaseName("IX_PersonalAccessTokens_UserId_RevokedAt");

        // Composite index for efficient token lookup
        builder.HasIndex(p => new { p.TokenIdentifier, p.RevokedAt, p.ExpiresAt })
            .HasDatabaseName("IX_PersonalAccessTokens_TokenIdentifier_RevokedAt_ExpiresAt");

        // Properties
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(p => p.TokenIdentifier)
            .HasMaxLength(8)
            .IsRequired();

        builder.Property(p => p.TokenHash)
            .HasMaxLength(255)
            .IsRequired()
            .ExcludeFromAuditTrail();

        builder.Property(p => p.UserId)
            .HasMaxLength(450)
            .IsRequired();

        builder.Property(p => p.Scopes)
            .HasMaxLength(4000); // Allows for JSON array of permission names

        builder.Property(p => p.ExpiresAt)
            .IsRequired();

        builder.Property(p => p.LastUsedAt);

        builder.Property(p => p.RevokedAt);

        builder.Property(p => p.RevokedBy).HasMaxLength(450);

        // Relationships
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}