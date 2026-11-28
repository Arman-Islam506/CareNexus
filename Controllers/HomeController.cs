using System.Diagnostics;
using CareNexus.Models;
using Microsoft.AspNetCore.Mvc;

namespace CareNexus.Controllers;

public class HomeController : Controller
{
    // The website's first page: the public home page (anyone can open it)
    public IActionResult Index()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
