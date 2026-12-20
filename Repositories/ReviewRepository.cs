using MongoDB.Driver;
using AspCoreFirstApp.Models;

namespace AspCoreFirstApp.Repositories
{
    public interface IReviewRepository
    {
        Task<List<MovieReview>> GetByMovieIdAsync(int movieId);
        Task AddAsync(MovieReview review);
        Task<double> GetAverageRatingAsync(int movieId);
    }

    public class ReviewRepository : IReviewRepository
    {
        private readonly IMongoCollection<MovieReview> _reviews;

        public ReviewRepository(IConfiguration config)
        {
            var client = new MongoClient(config["MongoDb:ConnectionString"] ?? "mongodb://localhost:27017");
            var db = client.GetDatabase(config["MongoDb:DatabaseName"] ?? "CinemaReviews");
            _reviews = db.GetCollection<MovieReview>("reviews");
        }

        public async Task<List<MovieReview>> GetByMovieIdAsync(int movieId)
            => await _reviews.Find(r => r.MovieId == movieId)
                .SortByDescending(r => r.CreatedAt)
                .ToListAsync();

        public async Task AddAsync(MovieReview review)
        {
            review.CreatedAt = DateTime.UtcNow;
            await _reviews.InsertOneAsync(review);
        }

        public async Task<double> GetAverageRatingAsync(int movieId)
        {
            var list = await GetByMovieIdAsync(movieId);
            return list.Count == 0 ? 0 : Math.Round(list.Average(r => r.Rating), 2);
        }
    }
}