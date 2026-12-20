using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AspCoreFirstApp.Models;
using AspCoreFirstApp.Services;

namespace AspCoreFirstApp.Controllers
{
    public class GenreController : Controller
    {
        private readonly IGenreService _genreService;
        public GenreController(IGenreService genreService) => _genreService = genreService;

        [AllowAnonymous]
        public async Task<IActionResult> Index() => View(await _genreService.GetAllAsync());

        [Authorize(Roles = "Admin")]
        public IActionResult Create() => View();

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name")] Genre genre)
        {
            if (!ModelState.IsValid) return View(genre);
            await _genreService.AddAsync(genre);
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(Guid id)
        {
            var g = await _genreService.GetByIdAsync(id);
            return g == null ? NotFound() : View(g);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Guid id, [Bind("Id,Name")] Genre genre)
        {
            if (id != genre.Id) return NotFound();
            if (!ModelState.IsValid) return View(genre);
            return await _genreService.UpdateAsync(id, genre.Name)
                ? RedirectToAction(nameof(Index))
                : NotFound();
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(Guid id)
        {
            var (ok, error) = await _genreService.DeleteAsync(id);
            if (!ok) TempData["Error"] = error;
            return RedirectToAction(nameof(Index));
        }
    }
}