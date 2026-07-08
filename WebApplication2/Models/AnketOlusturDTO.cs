using System.Collections.Generic;

namespace WebApplication2.Models
{
    public class AnketOlusturDTO
    {
        public string Baslik { get; set; }
        public string Aciklama { get; set; }
        public List<AnketOlusturSoruDTO> Sorular { get; set; }
    }

    public class AnketOlusturSoruDTO
    {
        public string Metin { get; set; }
        public List<string> Siklar { get; set; }
        public bool IsRequired { get; set; }
        public bool AllowMultiple { get; set; }

        public int? MaxSelectionLimit { get; set; }
    }

    public class OyKullanmaDTO
    {
        public int AnketId { get; set; }
        public int KullaniciId { get; set; }
        public List<int> SecilenSiklar { get; set; }
    }
}