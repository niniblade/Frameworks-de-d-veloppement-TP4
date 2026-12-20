// Models/Rental.cs
namespace AspCoreFirstApp.Models
{
    public class Rental
    {
        public int Id { get; set; }
        public int MovieId { get; set; } // Logical reference to CinemaDb (no navigation property)
        public int CustomerId { get; set; }
        public Customer? Customer { get; set; }
        public DateTime RentedAt { get; set; } = DateTime.UtcNow;
    }
}