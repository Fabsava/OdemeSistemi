using BusinessLayer.Services;
using EntityLayer.Entity;
using QuestPDF.Infrastructure;
using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;

namespace BusinessLayer.Manager;

public class QuestPdfReceiptRenderer : IReceiptRenderer
{
    static QuestPdfReceiptRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] RenderPaymentReceipt(
        Payment payment,
        Merchant merchant,
        ApplicationUser user,
        Invoice? invoice,
        IEnumerable<InvoiceItem>? items)
    {
        var culture = new CultureInfo("tr-TR");
        var created = payment.CompletedAt ?? payment.CreatedAt;
        var currency = string.IsNullOrWhiteSpace(payment.Currency) ? "TL" : payment.Currency;

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(30);
                page.Size(PageSizes.A4);
                page.DefaultTextStyle(x => x.FontSize(11));

                page.Header().Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text(merchant.MerchantName ?? "Firma")
                                  .FontSize(18).SemiBold();
                        col.Item().Text($"Makbuz No: {payment.PaymentId}");
                        col.Item().Text($"Tarih: {created.ToString("dd.MM.yyyy HH:mm", culture)}");
                    });
                    row.ConstantItem(80).AlignRight().Text("PAID")
                       .FontSize(22).Bold().FontColor(Colors.Green.Medium);
                });

                page.Content().Column(col =>
                {
                    col.Item().PaddingVertical(10).BorderBottom(1)
                        .Row(r =>
                        {
                            r.RelativeItem().Column(c2 =>
                            {
                                c2.Item().Text("Ödeyen").SemiBold();
                                c2.Item().Text(user.FullName ?? user.Email ?? "-");
                                c2.Item().Text(user.Email ?? "-").FontColor(Colors.Grey.Darken2);
                            });

                            r.RelativeItem().Column(c2 =>
                            {
                                c2.Item().Text("Alıcı").SemiBold();
                                c2.Item().Text(merchant.MerchantName ?? "-");
                                c2.Item().Text(merchant.NotificationEmail ?? "-").FontColor(Colors.Grey.Darken2);
                            });
                        });

                    // KALMLER
                    var itemList =
                        (items != null && items.Any())
                        ? items.Select(i => (
                                Name: i.Name,
                                Quantity: i.Quantity,
                                UnitPrice: i.UnitPrice,
                                Total: i.UnitPrice * i.Quantity
                            )).ToList()
                        : new List<(string Name, int Quantity, decimal UnitPrice, decimal Total)>
                          {
                                  (Name: $"Ödeme #{payment.PaymentId}", Quantity: 1, UnitPrice: payment.Amount, Total: payment.Amount)
                          };

                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(6); // Kalem
                            c.RelativeColumn(2); // Adet
                            c.RelativeColumn(3); // Birim
                            c.RelativeColumn(3); // Tutar
                        });

                        t.Header(h =>
                        {
                            h.Cell().Text("Kalem").SemiBold();
                            h.Cell().AlignRight().Text("Adet").SemiBold();
                            h.Cell().AlignRight().Text("Birim Fiyat").SemiBold();
                            h.Cell().AlignRight().Text("Tutar").SemiBold();
                        });

                        foreach (var it in itemList)
                        {
                            t.Cell().Text(it.Name);
                            t.Cell().AlignRight().Text(it.Quantity.ToString());
                            t.Cell().AlignRight().Text(it.UnitPrice.ToString("N2", culture) + " " + currency);
                            t.Cell().AlignRight().Text(it.Total.ToString("N2", culture) + " " + currency);
                        }
                    });

                    col.Item().AlignRight().PaddingTop(5).Text(text =>
                    {
                        text.Span("Genel Toplam: ").SemiBold();
                        text.Span(payment.Amount.ToString("N2", culture) + " " + currency).Bold();
                    });

                    if (invoice != null)
                    {
                        col.Item().Text($"Fatura: #{invoice.InvoiceId} — {invoice.Title}")
                                  .FontColor(Colors.Grey.Darken2).FontSize(10);
                    }

                    col.Item().PaddingTop(15).Text("Teşekkürler.").Italic();
                });

                page.Footer().AlignCenter().Text(merchant.MerchantName ?? "Firma")
                              .FontColor(Colors.Grey.Medium).FontSize(9);
            });
        });

        return doc.GeneratePdf();
    }

    public byte[] RenderMonthlyStatement(
           MonthlyStatement st,
           Merchant merchant,
           ApplicationUser? user,
           IEnumerable<MonthlyStatementLine> lines)
    {
        var culture = new CultureInfo("tr-TR");
        var currency = string.IsNullOrWhiteSpace(st.Currency) ? "TL" : st.Currency;
        var rows = (lines ?? System.Linq.Enumerable.Empty<MonthlyStatementLine>())
                    .OrderBy(x => x.InvoiceDate)
                    .ToList();

        var total = st.Subtotal - st.Discount + st.Surcharge;

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(30);
                page.Size(PageSizes.A4);
                page.DefaultTextStyle(x => x.FontSize(11));

                page.Header().Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text(merchant.MerchantName ?? "Firma")
                                  .FontSize(18).SemiBold();
                        col.Item().Text($"Aylık Konsolide — {st.Year}-{st.Month:00}");
                        if (!string.IsNullOrWhiteSpace(st.StatementNo))
                            col.Item().Text($"Belge No: {st.StatementNo}");
                        if (st.IssuedAt.HasValue)
                            col.Item().Text($"Düzenlenme: {st.IssuedAt.Value.ToString("dd.MM.yyyy HH:mm", culture)}");
                    });

                    var badge = st.Status?.ToUpperInvariant() switch
                    {
                        "PAID" => ("PAID", Colors.Green.Medium),
                        "CANCELED" => ("CANCELED", Colors.Grey.Medium),
                        _ => ("ISSUED", Colors.Blue.Medium)
                    };

                    row.ConstantItem(120).AlignRight().Text(badge.Item1)
                       .FontSize(22).Bold().FontColor(badge.Item2);
                });

                page.Content().Column(col =>
                {
                    col.Item().PaddingBottom(8).BorderBottom(1)
                        .Row(r =>
                        {
                            r.RelativeItem().Column(c2 =>
                            {
                                c2.Item().Text("Müşteri").SemiBold();
                                c2.Item().Text(user?.FullName ?? user?.Email ?? ("Kullanıcı #" + st.UserId));
                                if (!string.IsNullOrWhiteSpace(user?.Email))
                                    c2.Item().Text(user!.Email).FontColor(Colors.Grey.Darken2);
                            });

                            r.RelativeItem().Column(c2 =>
                            {
                                c2.Item().Text("Dönem").SemiBold();
                                c2.Item().Text($"{st.Year}-{st.Month:00}");
                                if (st.PaidAt.HasValue)
                                    c2.Item().Text($"Ödeme: {st.PaidAt.Value.ToString("dd.MM.yyyy HH:mm", culture)}");
                            });
                        });

                    // Satırlar tablosu
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(6); // Fatura
                            c.RelativeColumn(3); // Tarih
                            c.RelativeColumn(3); // Vade
                            c.RelativeColumn(3); // Tutar
                        });

                        t.Header(h =>
                        {
                            h.Cell().Text("Fatura").SemiBold();
                            h.Cell().Text("Tarih").SemiBold();
                            h.Cell().Text("Vade").SemiBold();
                            h.Cell().AlignRight().Text($"Tutar ({currency})").SemiBold();
                        });

                        if (!rows.Any())
                        {
                            t.Cell().ColumnSpan(4).Text("Bu döneme ait satır bulunamadı.")
                              .FontColor(Colors.Grey.Darken2);
                        }
                        else
                        {
                            foreach (var ln in rows)
                            {
                                t.Cell().Text($"#{ln.InvoiceId} - {ln.Description}");
                                t.Cell().Text(ln.InvoiceDate.ToString("dd.MM.yyyy", culture));
                                t.Cell().Text(ln.DueDate?.ToString("dd.MM.yyyy", culture) ?? "-");
                                t.Cell().AlignRight().Text(ln.Amount.ToString("N2", culture));
                            }
                        }
                    });

                    // Toplamlar
                    col.Item().PaddingTop(8).AlignRight().Column(sum =>
                    {
                        sum.Item().Text(txt =>
                        {
                            txt.Span("Ara Toplam: ").SemiBold();
                            txt.Span(st.Subtotal.ToString("N2", culture) + " " + currency);
                        });
                        sum.Item().Text(txt =>
                        {
                            txt.Span("İndirim: ").SemiBold();
                            txt.Span("-" + st.Discount.ToString("N2", culture) + " " + currency);
                        });
                        sum.Item().Text(txt =>
                        {
                            txt.Span("Masraf: ").SemiBold();
                            txt.Span(st.Surcharge.ToString("N2", culture) + " " + currency);
                        });
                        sum.Item().Text(txt =>
                        {
                            txt.Span("Genel Toplam: ").SemiBold();
                            txt.Span(total.ToString("N2", culture) + " " + currency).Bold();
                        });
                    });

                    col.Item().PaddingTop(14).Text("Teşekkürler.").Italic();
                });

                page.Footer().AlignCenter().Text(merchant.MerchantName ?? "Firma")
                              .FontColor(Colors.Grey.Medium).FontSize(9);
            });
        });

        return doc.GeneratePdf();
    }
}