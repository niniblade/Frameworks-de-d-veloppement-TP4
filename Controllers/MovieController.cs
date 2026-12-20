using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using AspCoreFirstApp.Models;
using AspCoreFirstApp.Services;
using AspCoreFirstApp.ViewModels;

namespace AspCoreFirstApp.Controllers
{
    public class MovieController : Controller
    {
        private readonly IMovieService _movieService;
        private readonly IGenreService _genreService;
        private readonly ICustomerService _customerService;
        private readonly ReviewService _reviewService;

        public MovieController(
            IMovieService movieService,
            IGenreService genreService,
            ICustomerService customerService,
            ReviewService reviewService)
        {
            _movieService = movieService;
            _genreService = genreService;
            _customerService = customerService;
            _reviewService = reviewService;
        }

        [AllowAnonymous]
        public async Task<IActionResult> Index(
            string? keyword, Guid? genreId, bool onlyAvailable = false,
            string? sortOrder = null, int page = 1, int pageSize = 5)
        {
            var (items, totalPages) = await _movieService.GetPagedCatalogAsync(
                keyword, genreId, onlyAvailable, sortOrder, page, pageSize);

            if (genreId.HasValue && onlyAvailable)
                await _movieService.GetAvailableByGenrePagedAsync(genreId.Value, sortOrder, page, pageSize);

            var genres = await _genreService.GetAllAsync();
            var vm = new MovieIndexVm
            {
                Movies = items,
                Genres = genres.Select(g => new SelectListItem
                {
                    Text = g.Name,
                    Value = g.Id.ToString(),
                    Selected = g.Id == genreId
                }).ToList(),
                Keyword = keyword,
                GenreId = genreId,
                OnlyAvailable = onlyAvailable,
                SortOrder = sortOrder,
                CurrentPage = Math.Clamp(page, 1, totalPages),
                TotalPages = totalPages
            };

            return View(vm);
        }

        [AllowAnonymous]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();
            var movie = await _movieService.GetByIdWithGenreAsync(id.Value);
            if (movie == null) return NotFound();

            var customers = await _customerService.GetAllAsync();
            var vm = new MovieDetailsViewModel
            {
                Movie = movie,
                Customers = customers.Select(c => new SelectListItem { Text = c.Name, Value = c.Id.ToString() }),
                Reviews = await _reviewService.GetByMovieIdAsync(movie.Id),
                AverageRating = await _reviewService.GetAverageRatingAsync(movie.Id)
            };
            return View(vm);
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create()
        {
            var genres = await _genreService.GetAllAsync();
            ViewData["GenreId"] = new SelectList(genres, "Id", "Name");
            return View();
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,GenreId")] Movie movie)
        {
            if (!ModelState.IsValid)
            {
                var genres = await _genreService.GetAllAsync();
                ViewData["GenreId"] = new SelectList(genres, "Id", "Name", movie.GenreId);
                return View(movie);
            }
            await _movieService.AddAsync(movie);
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var movie = await _movieService.GetByIdAsync(id.Value);
            if (movie == null) return NotFound();
            var genres = await _genreService.GetAllAsync();
            ViewData["GenreId"] = new SelectList(genres, "Id", "Name", movie.GenreId);
            return View(movie);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,GenreId")] Movie movie)
        {
            if (id != movie.Id) return NotFound();
            if (!ModelState.IsValid)
            {
                var genres = await _genreService.GetAllAsync();
                ViewData["GenreId"] = new SelectList(genres, "Id", "Name", movie.GenreId);
                return View(movie);
            }
            if (!await _movieService.UpdateAsync(id, movie.Name, movie.GenreId))
                return NotFound();
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var movie = await _movieService.GetByIdWithGenreAsync(id.Value);
            if (movie == null) return NotFound();
            return View(movie);
        }

        [HttpPost, ActionName("Delete")]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            await _movieService.DeleteAsync(id);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddReview(
            int movieId, string author, int rating, string comment, string? tags, bool isSpoiler, string? language)
        {
            await _reviewService.AddReviewAsync(new MovieReview
            {
                MovieId = movieId,
                Author = string.IsNullOrWhiteSpace(author) ? "Anonyme" : author.Trim(),
                Rating = Math.Clamp(rating, 1, 5),
                Comment = comment?.Trim() ?? string.Empty,
                Tags = string.IsNullOrWhiteSpace(tags)
                    ? new List<string>()
                    : tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
                IsSpoiler = isSpoiler ? true : null,
                Language = string.IsNullOrWhiteSpace(language) ? null : language.Trim()
            });
            return RedirectToAction(nameof(Details), new { id = movieId });
        }

        [AllowAnonymous]
        [Route("Movie/released/{year:int:regex(^\\d{{4}}$)}/{month:int:range(1,12)?}")]
        public IActionResult ByRelease(int year, int? month)
            => Content($"Year: {year}, Month: {(month.HasValue ? month.ToString() : "All")}");
    }
}