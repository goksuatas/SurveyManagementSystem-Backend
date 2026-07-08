using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Web;
using System.Web.Http;
using WebApplication2.Models;

namespace WebApplication2.Controllers
{
    [RoutePrefix("api/anket")]
    public class AnketController : ApiController
    {
        private SurveySystemDBEntities db = new SurveySystemDBEntities();

        
        [HttpPost]
        [Route("olustur")]
        public IHttpActionResult AnketOlustur([FromBody] AnketOlusturDTO model)
        {
            if (model == null || string.IsNullOrWhiteSpace(model.Baslik) || model.Sorular == null || !model.Sorular.Any())
            {
                return BadRequest("Lütfen geçerli bir anket başlığı ve en az bir soru ekleyin.");
            }

            try
            {
                Anketler yeniAnket = new Anketler
                {
                    Baslik = model.Baslik.Trim(),
                    Aciklama = model.Aciklama?.Trim(),
                    OlusturmaTarihi = DateTime.Now,
                    AktifMi = model.AktifMi,
                    BaslangicTarihi = model.BaslangicTarihi,
                    BitisTarihi = model.BitisTarihi,
                    KatilimciLimit = model.KatilimciLimit
                };
                db.Anketler.Add(yeniAnket);
                db.SaveChanges();

                foreach (var soruModel in model.Sorular)
                {
                    if (string.IsNullOrWhiteSpace(soruModel.Metin)) continue;

                    Sorular yeniSoru = new Sorular
                    {
                        AnketID = yeniAnket.ID,
                        SoruMetni = soruModel.Metin.Trim(),
                        IsRequired = soruModel.IsRequired,
                        AllowMultiple = soruModel.AllowMultiple
                    };
                    db.Sorular.Add(yeniSoru);
                    db.SaveChanges();

                    foreach (var sikMetni in soruModel.Siklar)
                    {
                        if (string.IsNullOrWhiteSpace(sikMetni)) continue;

                        Sıklar yeniSik = new Sıklar
                        {
                            SoruID = yeniSoru.ID,
                            SıkMetni = sikMetni.Trim()
                        };
                        db.Sıklar.Add(yeniSik);
                    }
                }
                db.SaveChanges();
                return Ok(new { basarili = true, mesaj = "Anket kriterleriyle birlikte başarıyla oluşturuldu!", anketId = yeniAnket.ID });
            }
            catch (Exception ex)
            {
                return InternalServerError(ex);
            }
        }

       
        [HttpGet]
        [Route("listele")]
        public IHttpActionResult AnketleriListele([FromUri] int page = 1, [FromUri] int pageLength = 10)
        {
            try
            {
                if (page < 1) page = 1;
                if (pageLength < 1) pageLength = 10;

                DateTime simdi = DateTime.Now;

                // Sadece manuel olarak aktif olan, başlama tarihi boş veya gelmiş olan, bitiş tarihi geçmemiş olanları filtrele
                var query = db.Anketler.Where(a => a.AktifMi == true
                    && (a.BaslangicTarihi == null || a.BaslangicTarihi <= simdi)
                    && (a.BitisTarihi == null || a.BitisTarihi >= simdi));

                var anketlerListesi = query.ToList();
                var filtrelenmisAnketler = new List<Anketler>();

                foreach (var anket in anketlerListesi)
                {
                    var soruIdleri = db.Sorular.Where(s => s.AnketID == anket.ID).Select(s => s.ID).ToList();
                    int mevcutKatilimciSayisi = db.Oylar.Where(o => soruIdleri.Contains(o.SoruID)).Select(o => o.KullaniciID).Distinct().Count();

                    if (anket.KatilimciLimit == null || mevcutKatilimciSayisi < anket.KatilimciLimit)
                    {
                        filtrelenmisAnketler.Add(anket);
                    }
                }

                int toplamAnketSayisi = filtrelenmisAnketler.Count;
                int toplamSayfaSayisi = (int)Math.Ceiling((double)toplamAnketSayisi / pageLength);

                var sayfalamaSonucu = filtrelenmisAnketler
                    .OrderByDescending(a => a.ID)
                    .Skip((page - 1) * pageLength)
                    .Take(pageLength)
                    .Select(anket => new
                    {
                        AnketID = anket.ID,
                        Baslik = anket.Baslik,
                        Aciklama = anket.Aciklama,
                        OlusturmaTarihi = anket.OlusturmaTarihi,
                        BaslangicTarihi = anket.BaslangicTarihi,
                        BitisTarihi = anket.BitisTarihi,
                        KatilimciLimit = anket.KatilimciLimit
                    }).ToList();

                return Ok(new
                {
                    currentPage = page,
                    pageLength = pageLength,
                    totalItems = toplamAnketSayisi,
                    totalPages = toplamSayfaSayisi,
                    surveys = sayfalamaSonucu
                });
            }
            catch (Exception ex)
            {
                return InternalServerError(ex);
            }
        }

        [HttpPost]
        [Route("oy-kullan")]
        public IHttpActionResult OyKullan([FromBody] OyKullanmaDTO model)
        {
            if (model == null) return BadRequest("Geçersiz istek.");

            try
            {
                var anket = db.Anketler.FirstOrDefault(a => a.ID == model.AnketId);
                if (anket == null) return NotFound();

                DateTime simdi = DateTime.Now;

                if (anket.AktifMi == false)
                {
                    return Ok(new { basarili = false, mesaj = "Bu anket yönetici tarafından kapatılmıştır." });
                }

                if (anket.BaslangicTarihi.HasValue && anket.BaslangicTarihi > simdi)
                {
                    return Ok(new { basarili = false, mesaj = $"Bu anket henüz başlamadı. Başlangıç tarihi: {anket.BaslangicTarihi:dd.MM.yyyy HH:mm}" });
                }

                if (anket.BitisTarihi.HasValue && anket.BitisTarihi < simdi)
                {
                    return Ok(new { basarili = false, mesaj = "Bu anketin oylama süresi sona ermiştir!" });
                }

                if (anket.KatilimciLimit.HasValue)
                {
                    var buAnketinSoruIdleri = db.Sorular.Where(s => s.AnketID == anket.ID).Select(s => s.ID).ToList();
                    int mevcutKatilimciSayisi = db.Oylar.Where(o => buAnketinSoruIdleri.Contains(o.SoruID)).Select(o => o.KullaniciID).Distinct().Count();

                    if (mevcutKatilimciSayisi >= anket.KatilimciLimit)
                    {
                        return Ok(new { basarili = false, mesaj = $"Bu anket maksimum katılımcı sınırına ({anket.KatilimciLimit} kişi) ulaştığı için kapanmıştır." });
                    }
                }

                var secilenSiklarListesi = model.SecilenSiklar ?? new List<int>();
                foreach (var sikId in secilenSiklarListesi)
                {
                    var sik = db.Sıklar.FirstOrDefault(s => s.ID == sikId);
                    if (sik == null) continue;

                    Oylar yeniOy = new Oylar
                    {
                        SıkID = sikId,
                        KullaniciID = 999,
                        OyTarihi = simdi,
                        SoruID = sik.SoruID
                    };
                    db.Oylar.Add(yeniOy);
                }
                db.SaveChanges();

                return Ok(new { basarili = true, mesaj = "Oyunuz başarıyla işlendi!" });
            }
            catch (Exception ex)
            {
                return InternalServerError(ex);
            }
        }

       
        [HttpPut]
        [Route("durum-degistir/{id}")]
        public IHttpActionResult AnketDurumDegistir(int id, [FromUri] bool aktiflikDurumu)
        {
            try
            {
                var anket = db.Anketler.FirstOrDefault(a => a.ID == id);
                if (anket == null) return NotFound();

                anket.AktifMi = aktiflikDurumu;
                db.SaveChanges();

                string durumMetni = aktiflikDurumu ? "aktif duruma getirildi" : "pasife alındı (kapatıldı)";
                return Ok(new { basarili = true, mesaj = $"Anket başarıyla {durumMetni}." });
            }
            catch (Exception ex)
            {
                return InternalServerError(ex);
            }
        }
    }

    public class AnketOlusturDTO
    {
        public string Baslik { get; set; }
        public string Aciklama { get; set; }
        public bool AktifMi { get; set; } = true;
        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
        public int? KatilimciLimit { get; set; }
        public List<SoruDTO> Sorular { get; set; }
    }

    public class SoruDTO
    {
        public string Metin { get; set; }
        public bool IsRequired { get; set; }
        public bool AllowMultiple { get; set; }
        public List<string> Siklar { get; set; }
    }

    public class OyKullanmaDTO
    {
        public int AnketId { get; set; }
        public List<int> SecilenSiklar { get; set; }
    }
}