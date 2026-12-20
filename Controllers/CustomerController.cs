using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using AspCoreFirstApp.Models;
using AspCoreFirstApp.Services;

namespace AspCoreFirstApp.Controllers
{
    [Authorize(Roles = "Admin")]
    public class CustomerController : Controller
    {
        private readonly ICustomerService _customerService;
        public CustomerController(ICustomerService customerService) => _customerService = customerService;

        public async Task<IActionResult> Index()
            => View(await _customerService.GetIndexProjectionAsync());

        public async Task<IActionResult> Create()
        {
            await LoadMembershipsAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Customer c)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                await LoadMembershipsAsync();
                return View(c);
            }
            await _customerService.CreateAsync(c);
            return RedirectToAction(nameof(Index));
        }

        private async Task LoadMembershipsAsync()
        {
            var list = await _customerService.GetMembershipTypesAsync();
            ViewBag.Memberships = list.Select(m => new SelectListItem { Text = m.Name, Value = m.Id.ToString() }).ToList();
        }
    }
}