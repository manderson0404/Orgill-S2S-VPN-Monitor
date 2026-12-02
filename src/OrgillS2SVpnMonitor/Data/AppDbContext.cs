using Microsoft.EntityFrameworkCore;
using OrgillS2SVpnMonitor.Models;

namespace OrgillS2SVpnMonitor.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<VpnTunnel> VpnTunnels => Set<VpnTunnel>();
    public DbSet<AlertContact> AlertContacts => Set<AlertContact>();
    public DbSet<AppStateRecord> AppStates => Set<AppStateRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<VpnTunnel>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasMaxLength(128);
            entity.Property(e => e.TopologyId).HasMaxLength(128);
            entity.Property(e => e.Name).HasMaxLength(256);
            entity.Property(e => e.DeviceId).HasMaxLength(128);
            entity.Property(e => e.DeviceName).HasMaxLength(128);
            entity.Property(e => e.SourceIp).HasMaxLength(64);
            entity.Property(e => e.SourceInterface).HasMaxLength(128);
            entity.Property(e => e.DestinationIp).HasMaxLength(64);
            entity.Property(e => e.DestinationName).HasMaxLength(256);
            entity.Property(e => e.VtiInterfaceName).HasMaxLength(128);
            entity.Property(e => e.VtiInterfaceIp).HasMaxLength(64);
            entity.Property(e => e.State).HasMaxLength(32);
            entity.Property(e => e.LastAlertedState).HasMaxLength(32);
        });

        modelBuilder.Entity<AlertContact>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Email).HasMaxLength(256).IsRequired();
            entity.Property(e => e.Name).HasMaxLength(128);
            entity.HasIndex(e => e.Email).IsUnique();
        });

        modelBuilder.Entity<AppStateRecord>(entity =>
        {
            entity.HasKey(e => e.Key);
            entity.Property(e => e.Key).HasMaxLength(128);
        });
    }
}
