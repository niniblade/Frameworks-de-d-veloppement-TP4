using Microsoft.EntityFrameworkCore;
using AspCoreFirstApp.Models;
using AspCoreFirstApp.Repositories;
using AspCoreFirstApp.ViewModels;

namespace AspCoreFirstApp.Services
{
    public interface IRentalService
    {
        // Concurrency-safe cross-DB rental (II.5 & Q10)
        Task<(bool Success, string? Error)> RentMovieAsync(int movieId, int customerId);

        // I.5 (9–12)
        Task<List<RentalHistoryItemVm>> GetLastRentalsAsync(int customerId, int n);
        Task<List<MostRentedMovieVm>> GetMostRentedMoviesAsync(int top);
        Task<List<MovieListItemVm>> GetNeverRentedMoviesAsync();
        Task<double> GetAverageRentalsPerCustomerAsync();

        // I.6 (Two-query batch strategy avoiding N+1)
        Task<List<RentalHistoryItemVm>> GetRentalHistoryAsync(int customerId);

        // Q11 (Ownership check in Service layer)
        Task<(RentalDetailsVm? Details, bool Forbidden)> GetRentalDetailsAsync(
            int rentalId, int? currentCustomerId, bool isAdmin);
    }

    public class RentalService : IRentalService
    {
        private readonly IMovieRepository _movieRepo;
        private readonly IGenericRepository<Rental> _rentalRepo;
        private readonly IGenericRepository<Customer> _customerRepo;

        public RentalService(
            IMovieRepository movieRepo,
            IGenericRepository<Rental> rentalRepo,
            IGenericRepository<Customer> customerRepo)
        {
            _movieRepo = movieRepo;
            _rentalRepo = rentalRepo;
            _customerRepo = customerRepo;
        }

        public async Task<(bool Success, string? Error)> RentMovieAsync(int movieId, int customerId)
        {
            var movie = await _movieRepo.GetByIdAsync(movieId);
            if (movie == null) return (false, "Film introuvable.");
            if (!movie.IsAvailable) return (false, "Ce film est déjà loué.");

            var customer = await _customerRepo.GetByIdAsync(customerId);
            if (customer == null) return (false, "Client introuvable.");

            // Step 1: Update Movie FIRST so SQL Server RowVersion catches concurrent rents
            movie.IsAvailable = false;
            try
            {
                await _movieRepo.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return (false, "Ce film vient d'être loué par un autre utilisateur. Veuillez rafraîchir.");
            }

            // Step 2: Insert Rental in RentalDbContext (compensate Catalog DB if it fails)
            try
            {
                await _rentalRepo.AddAsync(new Rental
                {
                    MovieId = movieId,
                    CustomerId = customerId,
                    RentedAt = DateTime.UtcNow
                });
                await _rentalRepo.SaveChangesAsync();
                return (true, null);
            }
            catch (Exception ex)
            {
                movie.IsAvailable = true;
                await _movieRepo.SaveChangesAsync();
                return (false, $"Échec de la location (compensation effectuée) : {ex.Message}");
            }
        }

        // #9 : Les n dernières locations d'un client
        public async Task<List<RentalHistoryItemVm>> GetLastRentalsAsync(int customerId, int n)
        {
            var rentals = await _rentalRepo.Query()
                .AsNoTracking()
                .Where(r => r.CustomerId == customerId)
                .OrderByDescending(r => r.RentedAt)
                .Take(n)
                .ToListAsync();

            return await MapWithMovieTitlesAsync(rentals);
        }

        // #10 : Les films les plus loués
        public async Task<List<MostRentedMovieVm>> GetMostRentedMoviesAsync(int top)
        {
            var stats = await _rentalRepo.Query()
                .AsNoTracking()
                .GroupBy(r => r.MovieId)
                .Select(g => new { MovieId = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .Take(top)
                .ToListAsync();

            var ids = stats.Select(s => s.MovieId).ToList();
            var titles = await _movieRepo.Query()
                .AsNoTracking()
                .Where(m => ids.Contains(m.Id))
                .ToDictionaryAsync(m => m.Id, m => m.Name);

            return stats.Select(s => new MostRentedMovieVm
            {
                MovieId = s.MovieId,
                MovieTitle = titles.TryGetValue(s.MovieId, out var t) ? t : "Film supprimé",
                RentalCount = s.Count
            }).ToList();
        }

        // #11 : Films jamais loués (deux contextes)
        public async Task<List<MovieListItemVm>> GetNeverRentedMoviesAsync()
        {
            var rentedIds = await _rentalRepo.Query()
                .AsNoTracking()
                .Select(r => r.MovieId)
                .Distinct()
                .ToListAsync();

            return await _movieRepo.Query()
                .AsNoTracking()
                .Where(m => !rentedIds.Contains(m.Id))
                .OrderBy(m => m.Name)
                .Select(m => new MovieListItemVm
                {
                    Id = m.Id,
                    Name = m.Name,
                    GenreName = m.Genre != null ? m.Genre.Name : "",
                    IsAvailable = m.IsAvailable
                })
                .ToListAsync();
        }

        // #12 : Moyenne du nombre de locations par client
        public async Task<double> GetAverageRentalsPerCustomerAsync()
        {
            if (!await _customerRepo.Query().AnyAsync())
                return 0;

            return await _customerRepo.Query()
                .AsNoTracking()
                .Select(c => (double)c.Rentals.Count())
                .AverageAsync();
        }

        // I.6 : Historique complet en 2 requêtes (pas de N+1)
        public async Task<List<RentalHistoryItemVm>> GetRentalHistoryAsync(int customerId)
        {
            var rentals = await _rentalRepo.Query()
                .AsNoTracking()
                .Where(r => r.CustomerId == customerId)
                .OrderByDescending(r => r.RentedAt)
                .ToListAsync();

            return await MapWithMovieTitlesAsync(rentals);
        }

        // Q11 : Détails d'une location avec contrôle de propriété côté service
        public async Task<(RentalDetailsVm? Details, bool Forbidden)> GetRentalDetailsAsync(
            int rentalId, int? currentCustomerId, bool isAdmin)
        {
            var rental = await _rentalRepo.Query()
                .Include(r => r.Customer)
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == rentalId);

            if (rental == null) return (null, false);

            // Prevent IDOR: only owner or Admin may view
            if (!isAdmin && (!currentCustomerId.HasValue || rental.CustomerId != currentCustomerId.Value))
                return (null, true);

            var movie = await _movieRepo.GetByIdAsync(rental.MovieId);

            return (new RentalDetailsVm
            {
                RentalId = rental.Id,
                MovieId = rental.MovieId,
                MovieTitle = movie?.Name ?? "Film supprimé",
                CustomerId = rental.CustomerId,
                CustomerName = rental.Customer?.Name ?? "Inconnu",
                RentedAt = rental.RentedAt
            }, false);
        }

        private async Task<List<RentalHistoryItemVm>> MapWithMovieTitlesAsync(List<Rental> rentals)
        {
            if (rentals.Count == 0) return new List<RentalHistoryItemVm>();

            var movieIds = rentals.Select(r => r.MovieId).Distinct().ToList();
            var titleMap = await _movieRepo.Query()
                .AsNoTracking()
                .Where(m => movieIds.Contains(m.Id))
                .ToDictionaryAsync(m => m.Id, m => m.Name);

            return rentals.Select(r => new RentalHistoryItemVm
            {
                RentalId = r.Id,
                MovieId = r.MovieId,
                MovieTitle = titleMap.TryGetValue(r.MovieId, out var title) ? title : "Film supprimé",
                RentedAt = r.RentedAt
            }).ToList();
        }
    }
}