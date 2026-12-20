namespace AspCoreFirstApp.Models
{
    public class CustomerIndexViewModel
    {
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string MembershipName { get; set; } = string.Empty;
        public int DiscountPercent { get; set; }
    }
}