using HelpDesk.Data;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole(DbSeeder.RoleAdmin))
            {
                return RedirectToAction("Dashboard", "Admin");
            }
            if (User.IsInRole(DbSeeder.RoleTechnician))
            {
                return RedirectToAction("Index", "Workstation");
            }
            return RedirectToAction("Index", "Tickets");
        }

        return RedirectToAction("Login", "Account");
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View("~/Views/Shared/Error.cshtml");
    }
}
