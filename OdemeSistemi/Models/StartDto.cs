using BusinessLayer.Models;

namespace OdemeSistemi.Models;

public class StartDto
{
    public string? CustomerIp { get; set; }
    public string? CustomerEmail { get; set; }
    public decimal? OverrideAmount { get; set; } // istersen dışarıdan tutar gönder
    public List<BasketItem>? Basket { get; set; } // yoksa tek kalem “Order Payment” kullanılır
}