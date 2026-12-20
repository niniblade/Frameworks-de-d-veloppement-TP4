using Microsoft.AspNetCore.Identity;

namespace AspCoreFirstApp.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string City { get; set; } = string.Empty;
        public int? CustomerId { get; set; } // Logical link to RentalDbContext (no cross-DB FK)
    }
}