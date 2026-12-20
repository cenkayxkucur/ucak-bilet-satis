using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using UcakBiletSatisi.Data;

namespace UcakBiletSatisi.Services;

// Çerezdeki rol ile veritabanındaki rolü her istekte karşılaştırır (Program.cs → OnValidatePrincipal).
// Neden: rol girişte çereze yazılır. Admin birinin rolünü değiştirdiğinde (AdminController.RolDegistir)
// bu kontrol olmasa kişi çerez süresince eski rolüyle devam ederdi; ör. Personel'likten alınan biri
// hâlâ uçuş silebilirdi. Her istekte tek küçük sorgu çalışır:
//   - kullanıcı silinmişse → oturum geçersiz sayılır ve çerez silinir
//   - rolü değişmişse → aynı istek yeni rolle değerlendirilir, çerez yeni rolle yeniden yazılır
public static class OturumDogrulayici
{
    public static async Task DogrulaAsync(CookieValidatePrincipalContext ctx)
    {
        var id = ctx.Principal?.KullaniciId();
        if (id is null || ctx.Principal!.Identity is not ClaimsIdentity kimlik)
            return;

        var db = ctx.HttpContext.RequestServices.GetRequiredService<UcakBiletContext>();
        var guncelRol = await db.Kullanicilar
            .Where(k => k.Id == id)
            .Select(k => k.Rol.Ad)
            .FirstOrDefaultAsync();

        if (guncelRol is null)                       // hesap silinmiş
        {
            ctx.RejectPrincipal();
            await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        if (kimlik.FindFirst(ClaimTypes.Role)?.Value != guncelRol)
        {
            if (kimlik.FindFirst(ClaimTypes.Role) is { } eski)
                kimlik.RemoveClaim(eski);
            kimlik.AddClaim(new Claim(ClaimTypes.Role, guncelRol));

            ctx.ReplacePrincipal(new ClaimsPrincipal(kimlik));   // bu istek yeni rolle değerlendirilir
            ctx.ShouldRenew = true;                              // çerez yeni rolle yeniden yazılır
        }
    }
}
