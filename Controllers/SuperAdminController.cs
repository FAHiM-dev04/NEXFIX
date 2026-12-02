
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;

namespace NEXFIX.Controllers;

[Authorize(Policy = "SuperAdminOnly")]
public class SuperAdminController : Controller
{
    private readonly ApplicationDbContext _db;

    public SuperAdminController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.TotalCompanies = await _db.Companies.CountAsync();

        ViewBag.TotalUsers = await _db.Users.CountAsync();

        ViewBag.ActiveUsers = await _db.Users
            .CountAsync(u => u.IsActive);

        return View();
    }
}
