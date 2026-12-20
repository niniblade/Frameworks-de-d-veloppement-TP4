using Microsoft.EntityFrameworkCore;
using AspCoreFirstApp.Models;
using AspCoreFirstApp.Repositories;

namespace AspCoreFirstApp.Services
{
    public interface IGenreService
    {
        Task<List<Genre>> GetAllAsync();
        Task<Genre?> GetByIdAsync(Guid id);
        Task AddAsync(Genre genre);
        Task<bool> UpdateAsync(Guid id, string name);
        Task<(bool Success, string? Error)> DeleteAsync(Guid id);
    }

    public class GenreService : IGenreService
    {
        private readonly IGenericRepository<Genre> _genreRepo;
        private readonly IMovieService _movieService;

        public GenreService(IGenericRepository<Genre> genreRepo, IMovieService movieService)
        {
            _genreRepo = genreRepo;
            _movieService = movieService;
        }

        public async Task<List<Genre>> GetAllAsync()
            => await _genreRepo.Query().AsNoTracking().OrderBy(g => g.Name).ToListAsync();

        public async Task<Genre?> GetByIdAsync(Guid id)
            => await _genreRepo.GetByIdAsync(id);

        public async Task AddAsync(Genre genre)
        {
            genre.Id = Guid.NewGuid();
            await _genreRepo.AddAsync(genre);
            await _genreRepo.SaveChangesAsync();
        }

        public async Task<bool> UpdateAsync(Guid id, string name)
        {
            var existing = await _genreRepo.GetByIdAsync(id);
            if (existing == null) return false;
            existing.Name = name;
            await _genreRepo.SaveChangesAsync();
            return true;
        }

        public async Task<(bool Success, string? Error)> DeleteAsync(Guid id)
        {
            if (!await _movieService.CanDeleteGenreAsync(id))
                return (false, "Impossible de supprimer ce genre car il contient des films.");

            var existing = await _genreRepo.GetByIdAsync(id);
            if (existing == null) return (false, "Genre introuvable.");

            _genreRepo.Remove(existing);
            await _genreRepo.SaveChangesAsync();
            return (true, null);
        }
    }
}