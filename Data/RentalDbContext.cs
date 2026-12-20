using Microsoft.EntityFrameworkCore;
using AspCoreFirstApp.Models;

namespace AspCoreFirstApp.Data
{
    public class RentalDbContext : DbContext
    {
        public RentalDbContext(DbContextOptions<RentalDbContext> options) : base(options) { }
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<Rental> Rentals => Set<Rental>();
        public DbSet<MembershipType> MembershipTypes => Set<MembershipType>();

        protected override void OnModelCreating(ModelBuilder mb)
        {
            mb.HasDefaultSchema("rental");

            mb.Entity<MembershipType>().HasData(
                new MembershipType { Id = 1, Name = "Standard", DiscountPercent = 0 },
                new MembershipType { Id = 2, Name = "Premium", DiscountPercent = 10 },
                new MembershipType { Id = 3, Name = "Gold", DiscountPercent = 20 }
            );

            mb.Entity<Customer>().HasData(
                new Customer { Id = 1, Name = "Amal Ben Salah", Email = "amal@example.com", MembershipTypeId = 1 },
                new Customer { Id = 2, Name = "Youssef Trabelsi", Email = "youssef@example.com", MembershipTypeId = 2 }
            );
        }
    }
}