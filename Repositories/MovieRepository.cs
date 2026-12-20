using Microsoft.EntityFrameworkCore;
using AspCoreFirstApp.Data;
using AspCoreFirstApp.Models;

namespace AspCoreFirstApp.Repositories
{
    public interface IMovieRepository : IGenericRepository<Movie>
    {
        Task<List<Movie>> GetByGenreAsync(Guid genreId);
        Task<List<Movie>> GetAvailableAsync();
    }

    public class MovieRepository : GenericRepository<Movie, ApplicationDbContext>, IMovieRepository
    {
        public MovieRepository(ApplicationDbContext context) : base(context) { }

        public async Task<List<Movie>> GetByGenreAsync(Guid genreId)
            => await _dbSet
                .Include(m => m.Genre)
                .AsNoTracking()
                .Where(m => m.GenreId == genreId)
                .ToListAsync();

        public async Task<List<Movie>> GetAvailableAsync()
            => await _dbSet
                .Include(m => m.Genre)
                .AsNoTracking()
                .Where(m => m.IsAvailable)
                .ToListAsync();
    }
}