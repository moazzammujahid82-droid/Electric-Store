using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using DatabaseApp.Models;

namespace DatabaseApp.Services;

/// <summary>Draws the two report tables (sales per product, technician workload) as an A4 PDF.</summary>
public static class ReportPdf
{
    const string Ink = "#172033", Muted = "#788397", Accent = "#F05454", Rule = "#E2E8F0", Tint = "#F1F5F9";

    public static void Create(string storeName, IReadOnlyList<ProductSalesRow> products,
                              IReadOnlyList<TechnicianRow> techs, Stream output)
    {
        QuestPDF.Settings.License = LicenseType.Community;   // free for students and small businesses

        Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(32);
            page.DefaultTextStyle(t => t.FontSize(10).FontColor(Ink));

            page.Header().Column(col =>
            {
                col.Item().Text(storeName).FontSize(9).FontColor(Muted);
                col.Item().PaddingTop(4).Text("Sales and technician report").FontSize(20).SemiBold().FontColor(Accent);
                col.Item().Text("Generated " + DateTime.Now.ToString("dd MMM yyyy HH:mm")).FontColor(Muted);
                col.Item().PaddingTop(8).LineHorizontal(1).LineColor(Rule);
            });

            page.Content().PaddingVertical(12).Column(col =>
            {
                col.Spacing(18);

                col.Item().Text("Sales per product").FontSize(13).SemiBold();
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(c => { c.RelativeColumn(4); c.RelativeColumn(1.2f); c.RelativeColumn(2); });
                    t.Header(h =>
                    {
                        Head(h.Cell(), "Product"); Head(h.Cell(), "Units sold", true); Head(h.Cell(), "Revenue (Rs.)", true);
                    });
                    foreach (var p in products)
                    {
                        Body(t.Cell(), p.ProductName);
                        Body(t.Cell(), p.UnitsSold.ToString("N0"), true);
                        Body(t.Cell(), p.Revenue.ToString("N2"), true);
                    }
                    if (products.Count == 0) t.Cell().ColumnSpan(3).Padding(6).Text("No sales yet.").FontColor(Muted);
                    else
                    {
                        Body(t.Cell(), "Total", bold: true);
                        Body(t.Cell(), products.Sum(p => p.UnitsSold).ToString("N0"), true, true);
                        Body(t.Cell(), products.Sum(p => p.Revenue).ToString("N2"), true, true);
                    }
                });

                col.Item().Text("Technician workload").FontSize(13).SemiBold();
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(c => { c.RelativeColumn(3); c.RelativeColumn(1); c.RelativeColumn(1); c.RelativeColumn(2); });
                    t.Header(h =>
                    {
                        Head(h.Cell(), "Technician"); Head(h.Cell(), "Total jobs", true);
                        Head(h.Cell(), "Open jobs", true); Head(h.Cell(), "Repair revenue (Rs.)", true);
                    });
                    foreach (var r in techs)
                    {
                        Body(t.Cell(), r.Technician);
                        Body(t.Cell(), r.TotalJobs.ToString(), true);
                        Body(t.Cell(), r.OpenJobs.ToString(), true);
                        Body(t.Cell(), r.Revenue.ToString("N2"), true);
                    }
                    if (techs.Count == 0) t.Cell().ColumnSpan(4).Padding(6).Text("No repairs yet.").FontColor(Muted);
                });
            });

            page.Footer().AlignCenter().Text(x =>
            {
                x.DefaultTextStyle(s => s.FontSize(8).FontColor(Muted));
                x.Span("Page "); x.CurrentPageNumber(); x.Span(" of "); x.TotalPages();
            });
        })).GeneratePdf(output);
    }

    static void Head(IContainer c, string text, bool right = false)
    {
        var cell = c.Background(Tint).BorderBottom(1).BorderColor(Rule).Padding(6);
        (right ? cell.AlignRight() : cell).Text(text).SemiBold().FontSize(9);
    }
    static void Body(IContainer c, string text, bool right = false, bool bold = false)
    {
        var cell = c.BorderBottom(1).BorderColor(Rule).Padding(6);
        var t = (right ? cell.AlignRight() : cell).Text(text);
        if (bold) t.SemiBold();
    }
}
