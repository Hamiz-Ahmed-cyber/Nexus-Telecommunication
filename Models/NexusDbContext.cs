using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Nexus.Models;

namespace Nexus.Data;

public partial class NexusDbContext : DbContext
{
    public NexusDbContext()
    {
    }

    public NexusDbContext(DbContextOptions<NexusDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<City> Cities { get; set; }

    public virtual DbSet<Connection> Connections { get; set; }

    public virtual DbSet<ConnectionType> ConnectionTypes { get; set; }

    public virtual DbSet<Customer> Customers { get; set; }

    public virtual DbSet<Employee> Employees { get; set; }

    public virtual DbSet<Equipment> Equipment { get; set; }

    public virtual DbSet<FeasibilityCheck> FeasibilityChecks { get; set; }

    public virtual DbSet<Invoice> Invoices { get; set; }

    public virtual DbSet<Order> Orders { get; set; }

    public virtual DbSet<OrderStatusHistory> OrderStatusHistories { get; set; }

    public virtual DbSet<Outlet> Outlets { get; set; }

    public virtual DbSet<Payment> Payments { get; set; }

    public virtual DbSet<Plan> Plans { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<UsageRecord> UsageRecords { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<Vendor> Vendors { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning To protect potentially sensitive information in your connection string, you should move it out of source code. You can avoid scaffolding the connection string by using the Name= syntax to read it from configuration - see https://go.microsoft.com/fwlink/?linkid=2131148. For more guidance on storing connection strings, see https://go.microsoft.com/fwlink/?LinkId=723263.
        => optionsBuilder.UseSqlServer("Server=localhost\\SQLEXPRESS;Database=NexusDb;Trusted_Connection=True;TrustServerCertificate=True;");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<City>(entity =>
        {
            entity.HasKey(e => e.CityId).HasName("PK__Cities__F2D21B769252EACE");

            entity.HasIndex(e => e.CityCode, "UQ__Cities__B488218C992C1EFB").IsUnique();

            entity.Property(e => e.CityCode)
                .HasMaxLength(3)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.CityName).HasMaxLength(60);
        });

        modelBuilder.Entity<Connection>(entity =>
        {
            entity.HasKey(e => e.AccountId).HasName("PK__Connecti__349DA5A611E88F3E");

            entity.Property(e => e.AccountId)
                .HasMaxLength(16)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.ActivatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.OrderId)
                .HasMaxLength(11)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.Status)
                .HasMaxLength(10)
                .HasDefaultValue(ConnectionStatus.Active);

            entity.HasOne(d => d.City).WithMany(p => p.Connections)
                .HasForeignKey(d => d.CityId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Connectio__CityI__03F0984C");

            entity.HasOne(d => d.Customer).WithMany(p => p.Connections)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Connectio__Custo__01142BA1");

            entity.HasOne(d => d.Equipment).WithMany(p => p.Connections)
                .HasForeignKey(d => d.EquipmentId)
                .HasConstraintName("FK__Connectio__Equip__02FC7413");

            entity.HasOne(d => d.Order).WithMany(p => p.Connections)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Connectio__Order__00200768");

            entity.HasOne(d => d.Plan).WithMany(p => p.Connections)
                .HasForeignKey(d => d.PlanId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Connectio__PlanI__02084FDA");
        });

        modelBuilder.Entity<ConnectionType>(entity =>
        {
            entity.HasKey(e => e.ConnectionTypeId).HasName("PK__Connecti__69EB7405D9DA9C97");

            entity.HasIndex(e => e.Code, "UQ__Connecti__A25C5AA7DA8580C2").IsUnique();

            entity.Property(e => e.Code)
                .HasMaxLength(1)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.Name).HasMaxLength(30);
            entity.Property(e => e.SecurityDeposit).HasColumnType("decimal(10, 2)");
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.CustomerId).HasName("PK__Customer__A4AE64D8DF9E9F17");

            entity.HasIndex(e => e.UserId, "UQ__Customer__1788CC4D63BEB107").IsUnique();

            entity.Property(e => e.Address).HasMaxLength(200);
            entity.Property(e => e.CompanyName).HasMaxLength(120);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.CustomerType)
                .HasMaxLength(12)
                .HasDefaultValue("Individual");
            entity.Property(e => e.Email).HasMaxLength(120);
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.Phone).HasMaxLength(20);

            entity.HasOne(d => d.City).WithMany(p => p.Customers)
                .HasForeignKey(d => d.CityId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Customers__CityI__571DF1D5");

            entity.HasOne(d => d.User).WithOne(p => p.Customer)
                .HasForeignKey<Customer>(d => d.UserId)
                .HasConstraintName("FK__Customers__UserI__5535A963");
        });

        modelBuilder.Entity<Employee>(entity =>
        {
            entity.HasKey(e => e.EmployeeId).HasName("PK__Employee__7AD04F1107F2B502");

            entity.HasIndex(e => e.UserId, "UQ__Employee__1788CC4DD1FF8701").IsUnique();

            entity.Property(e => e.Designation).HasMaxLength(50);
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.Phone).HasMaxLength(20);

            entity.HasOne(d => d.Outlet).WithMany(p => p.Employees)
                .HasForeignKey(d => d.OutletId)
                .HasConstraintName("FK__Employees__Outle__5165187F");

            entity.HasOne(d => d.User).WithOne(p => p.Employee)
                .HasForeignKey<Employee>(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Employees__UserI__5070F446");
        });

        modelBuilder.Entity<Equipment>(entity =>
        {
            entity.HasKey(e => e.EquipmentId).HasName("PK__Equipmen__34474479A96221C5");

            entity.Property(e => e.EquipmentType).HasMaxLength(10);
            entity.Property(e => e.Model).HasMaxLength(80);
            entity.Property(e => e.MonthlyCharge).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.UnitPrice).HasColumnType("decimal(10, 2)");

            entity.HasOne(d => d.Vendor).WithMany(p => p.Equipment)
                .HasForeignKey(d => d.VendorId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Equipment__Vendo__628FA481");
        });

        modelBuilder.Entity<FeasibilityCheck>(entity =>
        {
            entity.HasKey(e => e.CheckId).HasName("PK__Feasibil__86815766A1C33AA6");

            entity.Property(e => e.CheckedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.DistanceKm).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.OrderId)
                .HasMaxLength(11)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.Remarks).HasMaxLength(250);

            entity.HasOne(d => d.Order).WithMany(p => p.FeasibilityChecks)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Feasibili__Order__7B5B524B");

            entity.HasOne(d => d.Technician).WithMany(p => p.FeasibilityChecks)
                .HasForeignKey(d => d.TechnicianId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Feasibili__Techn__7C4F7684");
        });

        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.HasKey(e => e.InvoiceId).HasName("PK__Invoices__D796AAB5F5686065");

            entity.HasIndex(e => new { e.AccountId, e.BillingMonth }, "UQ_Invoice_Month").IsUnique();

            entity.Property(e => e.AccountId)
                .HasMaxLength(16)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.EquipmentCharge).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.GeneratedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.PlanCharge).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.Status)
                .HasMaxLength(10)
                .HasDefaultValue(InvoiceStatus.Unpaid);
            entity.Property(e => e.Subtotal).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TaxAmount).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TaxRate)
                .HasDefaultValue(12.24m)
                .HasColumnType("decimal(5, 2)");
            entity.Property(e => e.TotalAmount).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.UsageCharge).HasColumnType("decimal(12, 2)");

            entity.HasOne(d => d.Account).WithMany(p => p.Invoices)
                .HasForeignKey(d => d.AccountId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Invoices__Accoun__0B91BA14");
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.OrderId).HasName("PK__Orders__C3905BCF82732089");

            entity.Property(e => e.OrderId)
                .HasMaxLength(11)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.DepositPayable).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.DiscountPercent).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.InstallationAddress).HasMaxLength(200);
            entity.Property(e => e.NumberOfConnections).HasDefaultValue(1);
            entity.Property(e => e.OrderDate).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.SecurityDeposit).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue(OrderStatus.Pending);

            entity.HasOne(d => d.ConnectionType).WithMany(p => p.Orders)
                .HasForeignKey(d => d.ConnectionTypeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Orders__Connecti__6A30C649");

            entity.HasOne(d => d.Customer).WithMany(p => p.Orders)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Orders__Customer__693CA210");

            entity.HasOne(d => d.Outlet).WithMany(p => p.Orders)
                .HasForeignKey(d => d.OutletId)
                .HasConstraintName("FK__Orders__OutletId__6C190EBB");

            entity.HasOne(d => d.PlacedByEmployee).WithMany(p => p.Orders)
                .HasForeignKey(d => d.PlacedByEmployeeId)
                .HasConstraintName("FK__Orders__PlacedBy__6D0D32F4");

            entity.HasOne(d => d.Plan).WithMany(p => p.Orders)
                .HasForeignKey(d => d.PlanId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Orders__PlanId__6B24EA82");
        });

        modelBuilder.Entity<OrderStatusHistory>(entity =>
        {
            entity.HasKey(e => e.HistoryId).HasName("PK__OrderSta__4D7B4ABD39E76253");

            entity.ToTable("OrderStatusHistory");

            entity.Property(e => e.ChangedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.NewStatus).HasMaxLength(20);
            entity.Property(e => e.OldStatus).HasMaxLength(20);
            entity.Property(e => e.OrderId)
                .HasMaxLength(11)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.Remarks).HasMaxLength(250);

            entity.HasOne(d => d.ChangedByUser).WithMany(p => p.OrderStatusHistories)
                .HasForeignKey(d => d.ChangedByUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderStat__Chang__778AC167");

            entity.HasOne(d => d.Order).WithMany(p => p.OrderStatusHistories)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderStat__Order__76969D2E");
        });

        modelBuilder.Entity<Outlet>(entity =>
        {
            entity.HasKey(e => e.OutletId).HasName("PK__Outlets__7865F0CFAD05457F");

            entity.Property(e => e.Address).HasMaxLength(200);
            entity.Property(e => e.Name).HasMaxLength(80);
            entity.Property(e => e.Phone).HasMaxLength(20);

            entity.HasOne(d => d.City).WithMany(p => p.Outlets)
                .HasForeignKey(d => d.CityId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Outlets__CityId__4CA06362");
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(e => e.PaymentId).HasName("PK__Payments__9B556A389FD2E94A");

            entity.Property(e => e.Amount).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.Method)
                .HasMaxLength(20)
                .HasDefaultValue("Cash");
            entity.Property(e => e.OrderId)
                .HasMaxLength(11)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.PaidAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.PaymentType).HasMaxLength(20);

            entity.HasOne(d => d.Invoice).WithMany(p => p.Payments)
                .HasForeignKey(d => d.InvoiceId)
                .HasConstraintName("FK__Payments__Invoic__160F4887");

            entity.HasOne(d => d.Order).WithMany(p => p.Payments)
                .HasForeignKey(d => d.OrderId)
                .HasConstraintName("FK__Payments__OrderI__151B244E");

            entity.HasOne(d => d.ReceivedByUser).WithMany(p => p.Payments)
                .HasForeignKey(d => d.ReceivedByUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Payments__Receiv__17F790F9");
        });

        modelBuilder.Entity<Plan>(entity =>
        {
            entity.HasKey(e => e.PlanId).HasName("PK__Plans__755C22B7D5D100E1");

            entity.Property(e => e.BaseRate).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.BillingMode).HasMaxLength(20);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.LocalCallRate).HasColumnType("decimal(10, 4)");
            entity.Property(e => e.PlanName).HasMaxLength(80);
            entity.Property(e => e.StdCallRate).HasColumnType("decimal(10, 4)");

            entity.HasOne(d => d.ConnectionType).WithMany(p => p.Plans)
                .HasForeignKey(d => d.ConnectionTypeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Plans__Connectio__5DCAEF64");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.RoleId).HasName("PK__Roles__8AFACE1A0B3E8975");

            entity.HasIndex(e => e.RoleName, "UQ__Roles__8A2B6160F022BAB8").IsUnique();

            entity.Property(e => e.RoleName).HasMaxLength(30);
        });

        modelBuilder.Entity<UsageRecord>(entity =>
        {
            entity.HasKey(e => e.UsageId).HasName("PK__UsageRec__29B1972077A029B1");

            entity.HasIndex(e => new { e.AccountId, e.UsageMonth }, "UQ_Usage").IsUnique();

            entity.Property(e => e.AccountId)
                .HasMaxLength(16)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.HoursUsed).HasColumnType("decimal(8, 2)");

            entity.HasOne(d => d.Account).WithMany(p => p.UsageRecords)
                .HasForeignKey(d => d.AccountId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__UsageReco__Accou__1EA48E88");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("PK__Users__1788CC4C772E3062");

            entity.HasIndex(e => e.Username, "UQ__Users__536C85E4BB677A20").IsUnique();

            entity.HasIndex(e => e.Email, "UQ__Users__A9D10534174AAB82").IsUnique();

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Email).HasMaxLength(120);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.PasswordHash).HasMaxLength(500);
            entity.Property(e => e.Username).HasMaxLength(50);

            entity.HasOne(d => d.Role).WithMany(p => p.Users)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Users__RoleId__47DBAE45");
        });

        modelBuilder.Entity<Vendor>(entity =>
        {
            entity.HasKey(e => e.VendorId).HasName("PK__Vendors__FC8618F3D4270CBE");

            entity.Property(e => e.Address).HasMaxLength(200);
            entity.Property(e => e.ContactPerson).HasMaxLength(100);
            entity.Property(e => e.Email).HasMaxLength(120);
            entity.Property(e => e.Name).HasMaxLength(100);
            entity.Property(e => e.Phone).HasMaxLength(20);
        });
        modelBuilder.HasSequence("seq_Account");
        modelBuilder.HasSequence("seq_Order_B");
        modelBuilder.HasSequence("seq_Order_D");
        modelBuilder.HasSequence("seq_Order_T");
        modelBuilder.Entity<Order>().Property(e => e.Status).HasConversion<string>();
        modelBuilder.Entity<Connection>().Property(e => e.Status).HasConversion<string>();
        modelBuilder.Entity<Invoice>().Property(e => e.Status).HasConversion<string>();

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
