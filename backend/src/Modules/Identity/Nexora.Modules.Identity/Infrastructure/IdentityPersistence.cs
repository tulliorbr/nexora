using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Nexora.BuildingBlocks.Persistence;
using Nexora.Modules.Identity.Domain;

namespace Nexora.Modules.Identity.Infrastructure;

internal sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<UserToken> UserTokens => Set<UserToken>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => IdentityModelConfiguration.Apply(modelBuilder);
}

/// <summary>Entity configuration shared by the runtime context and the aggregated migrations model (DATA-000 §3.1).</summary>
public static class IdentityModelConfiguration
{
    private const string TokenHashCheck = "octet_length(token_hash) = 32";

    public static void Apply(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new UserTokenConfiguration());
        modelBuilder.ApplyConfiguration(new SessionConfiguration());
        modelBuilder.ApplyConfiguration(new RefreshTokenConfiguration());
    }

    private sealed class UserConfiguration : IEntityTypeConfiguration<User>
    {
        public void Configure(EntityTypeBuilder<User> builder)
        {
            builder.ToTable("users", SchemaNames.Identity, t =>
            {
                t.HasCheckConstraint("ck_users_status", "status IN ('PendingVerification','Active','Deleted')");
                t.HasCheckConstraint("ck_users_active_verified", "status <> 'Active' OR email_verified");
                t.HasCheckConstraint("ck_users_display_name", "char_length(display_name) BETWEEN 1 AND 100");
            });
            builder.HasKey(u => u.Id);
            builder.Property(u => u.Id).ValueGeneratedNever();
            builder.Property(u => u.Email).HasMaxLength(EmailAddress.MaxLength).IsRequired();
            builder.Property(u => u.EmailNormalized).HasMaxLength(EmailAddress.MaxLength).IsRequired();
            builder.Property(u => u.PasswordHash).HasMaxLength(512);
            builder.Property(u => u.DisplayName).HasMaxLength(100).IsRequired();
            builder.Property(u => u.SecurityStamp).HasMaxLength(64).IsRequired();
            builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            builder.Property(u => u.TermsVersion).HasMaxLength(32).IsRequired();
            builder.HasIndex(u => u.EmailNormalized).IsUnique().HasDatabaseName("ux_users_email_normalized");
            builder.HasIndex(u => new { u.Status, u.CreatedAt })
                .HasFilter("status = 'PendingVerification'")
                .HasDatabaseName("ix_users_pending_created");
        }
    }

    private sealed class UserTokenConfiguration : IEntityTypeConfiguration<UserToken>
    {
        public void Configure(EntityTypeBuilder<UserToken> builder)
        {
            builder.ToTable("user_tokens", SchemaNames.Identity, t =>
            {
                t.HasCheckConstraint("ck_user_tokens_purpose", "purpose IN ('EmailVerification','PasswordReset')");
                t.HasCheckConstraint("ck_user_tokens_hash", TokenHashCheck);
            });
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Id).ValueGeneratedNever();
            builder.Property(t => t.Purpose).HasConversion<string>().HasMaxLength(32).IsRequired();
            builder.Property(t => t.TokenHash).IsRequired();
            builder.HasIndex(t => t.TokenHash).IsUnique().HasDatabaseName("ux_user_tokens_token_hash");
            builder.HasIndex(t => new { t.UserId, t.Purpose })
                .HasFilter("consumed_at IS NULL")
                .HasDatabaseName("ix_user_tokens_active");
            builder.HasIndex(t => t.ExpiresAt).HasDatabaseName("ix_user_tokens_expires_at");
            builder.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    private sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
    {
        private static readonly ValueConverter<SessionRevokeReason, string> RevokeReasonConverter = new(
            v => ToColumn(v),
            v => FromColumn(v));

        public void Configure(EntityTypeBuilder<Session> builder)
        {
            builder.ToTable("sessions", SchemaNames.Identity, t =>
            {
                t.HasCheckConstraint("ck_sessions_auth_method", "auth_method IN ('password','google')");
                t.HasCheckConstraint("ck_sessions_expiry", "idle_expires_at <= absolute_expires_at");
                t.HasCheckConstraint("ck_sessions_revoke_reason",
                    "revoke_reason IN ('logout','user_revoked','password_reset','password_changed','refresh_reuse','session_limit','account_deleted')");
                t.HasCheckConstraint("ck_sessions_revoked_consistency", "(revoked_at IS NULL) = (revoke_reason IS NULL)");
            });
            builder.HasKey(s => s.Id);
            builder.Property(s => s.Id).ValueGeneratedNever();
            builder.Property(s => s.AuthMethod).HasMaxLength(16).IsRequired();
            builder.Property(s => s.DeviceLabel).HasMaxLength(100).IsRequired();
            builder.Property(s => s.UserAgent).HasMaxLength(Session.MaxUserAgentLength);
            builder.Property(s => s.CreatedIp).HasColumnType("inet");
            builder.Property(s => s.LastIp).HasColumnType("inet");
            builder.Property(s => s.RevokeReason).HasConversion(RevokeReasonConverter).HasMaxLength(32);
            builder.HasIndex(s => new { s.UserId, s.LastSeenAt })
                .IsDescending(false, true)
                .HasFilter("revoked_at IS NULL")
                .HasDatabaseName("ix_sessions_user_active");
            builder.HasIndex(s => s.AbsoluteExpiresAt).HasDatabaseName("ix_sessions_absolute_expires_at");
            builder.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        }

        private static string ToColumn(SessionRevokeReason reason) => reason switch
        {
            SessionRevokeReason.Logout => "logout",
            SessionRevokeReason.UserRevoked => "user_revoked",
            SessionRevokeReason.PasswordReset => "password_reset",
            SessionRevokeReason.PasswordChanged => "password_changed",
            SessionRevokeReason.RefreshReuse => "refresh_reuse",
            SessionRevokeReason.SessionLimit => "session_limit",
            SessionRevokeReason.AccountDeleted => "account_deleted",
            _ => throw new ArgumentOutOfRangeException(nameof(reason)),
        };

        private static SessionRevokeReason FromColumn(string value) =>
            Enum.GetValues<SessionRevokeReason>().Single(r => ToColumn(r) == value);
    }

    private sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
    {
        public void Configure(EntityTypeBuilder<RefreshToken> builder)
        {
            builder.ToTable("refresh_tokens", SchemaNames.Identity, t => t.HasCheckConstraint("ck_refresh_tokens_hash", TokenHashCheck));
            builder.HasKey(r => r.Id);
            builder.Property(r => r.Id).ValueGeneratedNever();
            builder.Property(r => r.TokenHash).IsRequired();
            builder.HasIndex(r => r.TokenHash).IsUnique().HasDatabaseName("ux_refresh_tokens_token_hash");
            builder.HasIndex(r => r.SessionId, "ix_refresh_tokens_session");
            // A single live token per family, enforced by the database (DATA-000 §3.1).
            builder.HasIndex(r => r.SessionId, "ux_refresh_tokens_live_per_session")
                .IsUnique()
                .HasFilter("used_at IS NULL");
            builder.HasOne<Session>().WithMany().HasForeignKey(r => r.SessionId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<RefreshToken>().WithMany().HasForeignKey(r => r.ReplacedById).OnDelete(DeleteBehavior.SetNull);
        }
    }
}
