using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UcakBiletSatisi.Data;
using UcakBiletSatisi.Models;

namespace UcakBiletSatisi.Controllers;

// Ana sayfa ve hata sayfası herkese açık
[AllowAnonymous]
public class HomeController : Controller
{
    private readonly UcakBiletContext _db;

    public HomeController(UcakBiletContext db) => _db = db;

    // GET / → arama formu. Sonuçlar sayfa açılınca ve form değişince AJAX ile gelir (/Ucus/Ara).
    public async Task<IActionResult> Index()
    {
        // Şehir önerileri: kalkışı ilerideki uçuşlardaki şehirler (datalist)
        ViewData["Sehirler"] = await _db.Ucuslar
            .Where(u => u.KalkisZamani > DateTime.UtcNow)
            .Select(u => u.KalkisSehir)
            .Union(_db.Ucuslar.Where(u => u.KalkisZamani > DateTime.UtcNow).Select(u => u.VarisSehir))
            .OrderBy(s => s)
            .ToListAsync();

        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
