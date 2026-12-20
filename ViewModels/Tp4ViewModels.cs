using AspCoreFirstApp.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AspCoreFirstApp.ViewModels
{
    public class MovieListItemVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string GenreName { get; set; } = string.Empty;
        public bool IsAvailable { get; set; }
    }

    public class GenreCountVm
    {
        public Guid GenreId { get; set; }
        public string GenreName { get; set; } = string.Empty;
        public int MovieCount { get; set; }
    }

    public class RentalHistoryItemVm
    {
        public int RentalId { get; set; }
        public int MovieId { get; set; }
        public string MovieTitle { get; set; } = string.Empty;
        public DateTime RentedAt { get; set; }
    }

    public class MostRentedMovieVm
    {
        public int MovieId { get; set; }
        public string MovieTitle { get; set; } = string.Empty;
        public int RentalCount { get; set; }
    }

    public class RentalDetailsVm
    {
        public int RentalId { get; set; }
        public int MovieId { get; set; }
        public string MovieTitle { get; set; } = string.Empty;
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public DateTime RentedAt { get; set; }
    }

    public class UserListItemVm
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Roles { get; set; } = string.Empty;
    }

    public class MovieIndexVm
    {
        public List<MovieListItemVm> Movies { get; set; } = new();
        public List<SelectListItem> Genres { get; set; } = new();
        public string? Keyword { get; set; }
        public Guid? GenreId { get; set; }
        public bool OnlyAvailable { get; set; }
        public string? SortOrder { get; set; }
        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
    }
}