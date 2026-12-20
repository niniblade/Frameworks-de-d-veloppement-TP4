using Microsoft.AspNetCore.Mvc.Rendering;

namespace AspCoreFirstApp.Models
{
    public class MovieDetailsViewModel
    {
        public Movie Movie { get; set; } = null!;
        public IEnumerable<SelectListItem> Customers { get; set; } = Enumerable.Empty<SelectListItem>();
        public List<MovieReview> Reviews { get; set; } = new();
        public double AverageRating { get; set; }
    }
}