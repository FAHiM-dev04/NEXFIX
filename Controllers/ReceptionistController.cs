
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using System.Security.Claims;

namespace NEXFIX.Controllers;

[Authorize(Roles = "Receptionist")]
public class ReceptionistController : Controller
{
    private readonly ApplicationDbContext _db;

    public ReceptionistController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var companyIdValue = User.FindFirstValue("CompanyId");

        if (!int.TryParse(companyIdValue, out int companyId))
        {
            return Forbid();
        }

        var company = await _db.Companies
            .FirstOrDefaultAsync(c =>
                c.CompanyId == companyId && c.IsActive);

        if (company == null)
        {
            return Forbid();
        }

        ViewBag.CompanyName = company.CompanyName;
        ViewBag.ReceptionistName =
            User.FindFirstValue(ClaimTypes.Name) ?? "Receptionist";

        return View();
    }
}
