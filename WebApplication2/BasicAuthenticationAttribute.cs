using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Http.Controllers;
using System.Web.Http.Filters;
using WebApplication2.Models; // Veritabanı modellerine erişmek için

namespace WebApplication2
{
    public class BasicAuthenticationAttribute : AuthorizationFilterAttribute
    {
        public override void OnAuthorization(HttpActionContext actionContext)
        {
            var authHeader = actionContext.Request.Headers.Authorization;

            if (authHeader != null && authHeader.Scheme.Equals("Basic", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string credentials = Encoding.UTF8.GetString(Convert.FromBase64String(authHeader.Parameter));
                    string[] parts = credentials.Split(':');

                    string username = parts[0].Trim();
                    string password = parts[1].Trim();

                    // 1. Durum: Eğer giren kişi admisse (Anket Oluşturmak için)
                    if (username == "admin" && password == "Yonetici123!")
                    {
                        var adminIdentity = new GenericIdentity(username);
                        var adminPrincipal = new GenericPrincipal(adminIdentity, new[] { "Admin" });
                        Thread.CurrentPrincipal = adminPrincipal;
                        return;
                    }

                    // 2. Durum: Eğer giren kişi normal kullanıcıysa (Oy Kullanmak için)
                    using (SurveySystemDBEntities db = new SurveySystemDBEntities())
                    {
                        // Veritabanındaki Kullanıcılar tablonun adına göre burayı düzenleyebilirsin.
                        // Örnek olarak tablonun adının 'Kullanicilar' ve alanların 'KullaniciAdi', 'Sifre' olduğunu varsayıyorum:
                        var kullanici = db.Kullanicilar.FirstOrDefault(k => k.KullaniciAdi == username && k.Sifre == password);

                        if (kullanici != null)
                        {
                            // Giriş başarılı! Kullanıcının veritabanındaki ID'sini Identity Name olarak saklıyoruz ki Controller'dan erişebilelim.
                            var userIdentity = new GenericIdentity(kullanici.ID.ToString());
                            var userPrincipal = new GenericPrincipal(userIdentity, new[] { "User" });
                            Thread.CurrentPrincipal = userPrincipal;
                            return;
                        }
                    }
                }
                catch
                {
                    // Hata durumunda akış aşağıya düşecek ve Unauthorized dönecek
                }
            }

            // Kimlik doğrulanamadıysa engelle
            actionContext.Response = actionContext.Request.CreateResponse(HttpStatusCode.Unauthorized);
            actionContext.Response.Headers.Add("WWW-Authenticate", "Basic realm=\"AnketSistemi\"");
        }
    }
}