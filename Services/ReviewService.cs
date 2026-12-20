using AspCoreFirstApp.Models;
using AspCoreFirstApp.Repositories;

namespace AspCoreFirstApp.Services
{
    public class ReviewService
    {
        private readonly IReviewRepository _reviewRepo;
        public ReviewService(IReviewRepository reviewRepo) => _reviewRepo = reviewRepo;

        public Task<List<MovieReview>> GetByMovieIdAsync(int movieId) => _reviewRepo.GetByMovieIdAsync(movieId);
        public Task AddReviewAsync(MovieReview review) => _reviewRepo.AddAsync(review);
        public Task<double> GetAverageRatingAsync(int movieId) => _reviewRepo.GetAverageRatingAsync(movieId);
    }
}