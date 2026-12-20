using Microsoft.EntityFrameworkCore;
using AspCoreFirstApp.Models;
using AspCoreFirstApp.Repositories;
using AspCoreFirstApp.ViewModels;

namespace AspCoreFirstApp.Services
{
    public interface IMovieService
    {
        // I.4 (1–4)
        Task<List<Movie>> GetByGenreAsync(Guid genreId);
        Task<List<Movie>> GetAllSortedByNameThenGenreAsync();
        Task<List<Movie>> GetMoviesByGenreIdAsync(Guid genreId);
        Task<(List<Movie> Items, int TotalPages)> GetAvailableByGenrePagedAsync(
            Guid genreId, string? sortOrder, int page, int pageSize);
        Task<List<Movie>> DemoEarlyToListAsync(Guid genreId, int page, int pageSize);

        // I.5 (5–8)
        Task<List<MovieListItemVm>> GetMovieListAsync();
        Task<List<GenreCountVm>> GetMovieCountByGenreAsync();
        Task<List<MovieListItemVm>> SearchAsync(string? keyword, Guid? genreId, bool onlyAvailable);
        Task<bool> CanDeleteGenreAsync(Guid genreId);

        // CRUD helpers for MovieController
        Task<(List<MovieListItemVm> Items, int TotalPages)> GetPagedCatalogAsync(
            string? keyword, Guid? genreId, bool onlyAvailable, string? sortOrder, int page, int pageSize);
        Task<Movie?> GetByIdWithGenreAsync(int id);
        Task<Movie?> GetByIdAsync(int id);
        Task AddAsync(Movie movie);
        Task<bool> UpdateAsync(int id, string name, Guid genreId);
        Task<bool> DeleteAsync(int id);
    }

    public class MovieService : IMovieService
    {
        private readonly IMovieRepository _movieRepo;
        private readonly IGenericRepository<Genre> _genreRepo;

        public MovieService(IMovieRepository movieRepo, IGenericRepository<Genre> genreRepo)
        {
            _movieRepo = movieRepo;
            _genreRepo = genreRepo;
        }

        // #1 : Films d'un genre choisi
        public async Task<List<Movie>> GetByGenreAsync(Guid genreId)
            => await _movieRepo.GetByGenreAsync(genreId);

        // #2 : Tous les films triés par Nom puis Genre
        public async Task<List<Movie>> GetAllSortedByNameThenGenreAsync()
            => await _movieRepo.Query()
                .Include(m => m.Genre)
                .AsNoTracking()
                .OrderBy(m => m.Name)
                .ThenBy(m => m.Genre!.Name)
                .ToListAsync();

        // #3 : Récupérer les films par GenreId (dot notation via Query)
        public async Task<List<Movie>> GetMoviesByGenreIdAsync(Guid genreId)
            => await _movieRepo.Query()
                .Include(m => m.Genre)
                .AsNoTracking()
                .Where(m => m.GenreId == genreId)
                .ToListAsync();

        // #4 : Films disponibles d'un genre avec tri, pagination et ToQueryString()
        public async Task<(List<Movie> Items, int TotalPages)> GetAvailableByGenrePagedAsync(
            Guid genreId, string? sortOrder, int page, int pageSize)
        {
            var query = _movieRepo.Query()
                .Include(m => m.Genre)
                .AsNoTracking()
                .Where(m => m.GenreId == genreId && m.IsAvailable);

            query = sortOrder == "name_desc"
                ? query.OrderByDescending(m => m.Name)
                : query.OrderBy(m => m.Name);

            int total = await query.CountAsync();
            int totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            page = Math.Clamp(page, 1, totalPages);

            var pagedQuery = query.Skip((page - 1) * pageSize).Take(pageSize);

            // Prints the real SQL with OFFSET ... ROWS FETCH NEXT ... ROWS ONLY
            Console.WriteLine("=== REQUETE #4 (DEFERRED / SQL PAGINATION) ===\n" + pagedQuery.ToQueryString());

            var items = await pagedQuery.ToListAsync();
            return (items, totalPages);
        }

        // #4 bis : Anti-pattern volontaire avec ToList() trop tôt (pour le rapport)
        public async Task<List<Movie>> DemoEarlyToListAsync(Guid genreId, int page, int pageSize)
        {
            var baseQuery = _movieRepo.Query()
                .Include(m => m.Genre)
                .AsNoTracking()
                .Where(m => m.GenreId == genreId && m.IsAvailable);

            // NO OFFSET/FETCH in SQL: loads ALL matching rows into RAM first!
            Console.WriteLine("=== REQUETE #4 BIS (EARLY ToList() / NO SQL SKIP-TAKE) ===\n" + baseQuery.ToQueryString());

            var allInMemory = await baseQuery.ToListAsync();
            return allInMemory
                .OrderBy(m => m.Name)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();
        }

        // #5 : Projection vers MovieListItemVm (Select)
        public async Task<List<MovieListItemVm>> GetMovieListAsync()
            => await _movieRepo.Query()
                .AsNoTracking()
                .OrderBy(m => m.Name)
                .Select(m => new MovieListItemVm
                {
                    Id = m.Id,
                    Name = m.Name,
                    GenreName = m.Genre != null ? m.Genre.Name : "",
                    IsAvailable = m.IsAvailable
                })
                .ToListAsync();

        // #6 : Nombre de films par genre (inclut les genres avec 0 film)
        public async Task<List<GenreCountVm>> GetMovieCountByGenreAsync()
            => await _genreRepo.Query()
                .AsNoTracking()
                .Select(g => new GenreCountVm
                {
                    GenreId = g.Id,
                    GenreName = g.Name,
                    MovieCount = g.Movies.Count()
                })
                .OrderByDescending(x => x.MovieCount)
                .ToListAsync();

        // #7 : Recherche dynamique composée (Where chaîné, insensible à la casse)
        public async Task<List<MovieListItemVm>> SearchAsync(string? keyword, Guid? genreId, bool onlyAvailable)
        {
            IQueryable<Movie> query = _movieRepo.Query().AsNoTracking();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                string term = keyword.Trim().ToLower();
                query = query.Where(m => m.Name.ToLower().Contains(term));
            }

            if (genreId.HasValue)
                query = query.Where(m => m.GenreId == genreId.Value);

            if (onlyAvailable)
                query = query.Where(m => m.IsAvailable);

            return await query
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

        // #8 : Peut-on supprimer ce genre ? (Any / All)
        public async Task<bool> CanDeleteGenreAsync(Guid genreId)
            => !await _movieRepo.Query().AnyAsync(m => m.GenreId == genreId);
        // Equivalent with All: => await _movieRepo.Query().AllAsync(m => m.GenreId != genreId);

        public async Task<(List<MovieListItemVm> Items, int TotalPages)> GetPagedCatalogAsync(
            string? keyword, Guid? genreId, bool onlyAvailable, string? sortOrder, int page, int pageSize)
        {
            IQueryable<Movie> query = _movieRepo.Query().Include(m => m.Genre).AsNoTracking();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                string term = keyword.Trim().ToLower();
                query = query.Where(m => m.Name.ToLower().Contains(term));
            }
            if (genreId.HasValue)
                query = query.Where(m => m.GenreId == genreId.Value);
            if (onlyAvailable)
                query = query.Where(m => m.IsAvailable);

            query = sortOrder switch
            {
                "name_desc" => query.OrderByDescending(m => m.Name),
                "genre" => query.OrderBy(m => m.Genre!.Name).ThenBy(m => m.Name),
                "genre_desc" => query.OrderByDescending(m => m.Genre!.Name).ThenBy(m => m.Name),
                _ => query.OrderBy(m => m.Name)
            };

            int total = await query.CountAsync();
            int totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            page = Math.Clamp(page, 1, totalPages);

            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(m => new MovieListItemVm
                {
                    Id = m.Id,
                    Name = m.Name,
                    GenreName = m.Genre != null ? m.Genre.Name : "",
                    IsAvailable = m.IsAvailable
                })
                .ToListAsync();

            return (items, totalPages);
        }

        public async Task<Movie?> GetByIdWithGenreAsync(int id)
            => await _movieRepo.Query().Include(m => m.Genre).AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == id);

        public async Task<Movie?> GetByIdAsync(int id)
            => await _movieRepo.GetByIdAsync(id);

        public async Task AddAsync(Movie movie)
        {
            movie.IsAvailable = true;
            await _movieRepo.AddAsync(movie);
            await _movieRepo.SaveChangesAsync();
        }

        public async Task<bool> UpdateAsync(int id, string name, Guid genreId)
        {
            var existing = await _movieRepo.GetByIdAsync(id);
            if (existing == null) return false;
            existing.Name = name;
            existing.GenreId = genreId;
            await _movieRepo.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await _movieRepo.GetByIdAsync(id);
            if (existing == null) return false;
            _movieRepo.Remove(existing);
            await _movieRepo.SaveChangesAsync();
            return true;
        }
    }
}