using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using AspCoreFirstApp.Models;
using AspCoreFirstApp.Services;

namespace AspCoreFirstApp.Controllers
{
    [Authorize]
    public class RentalController : Controller
    {
        private readonly IRentalService _rentalService;
        private readonly UserManager<ApplicationUser> _userManager;

        public RentalController(IRentalService rentalService, UserManager<ApplicationUser> userManager)
        {
            _rentalService = rentalService;
            _userManager = userManager;
        }

        [HttpPost("/Rental/Louer/{movieId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Louer(int movieId)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null) return Challenge();

            var user = await _userManager.FindByIdAsync(userId);
            if (user?.CustomerId == null)
            {
                TempData["Error"] = "Aucun profil client lié à ce compte.";
                return RedirectToAction("Details", "Movie", new { id = movieId });
            }

            var (success, error) = await _rentalService.RentMovieAsync(movieId, user.CustomerId.Value);
            if (!success)
            {
                TempData["Error"] = error;
                return RedirectToAction("Details", "Movie", new { id = movieId });
            }

            TempData["Success"] = "Film loué avec succès !";
            return RedirectToAction(nameof(MesLocations));
        }

        [HttpGet("/Rental/MesLocations")]
        public async Task<IActionResult> MesLocations()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user?.CustomerId == null) return View(new List<AspCoreFirstApp.ViewModels.RentalHistoryItemVm>());

            var history = await _rentalService.GetRentalHistoryAsync(user.CustomerId.Value);
            return View(history);
        }

        // Q11 : Détails d'une location protégé contre IDOR
        [HttpGet("/Rental/Details/{id:int}")]
        public async Task<IActionResult> Details(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            bool isAdmin = User.IsInRole("Admin");

            var (details, forbidden) = await _rentalService.GetRentalDetailsAsync(id, user?.CustomerId, isAdmin);
            if (forbidden) return Forbid();
            if (details == null) return NotFound();

            return View(details);
        }
    }
}