using System.Globalization;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace Server.Services.Claims;

/// <summary>Renders the payment summary without medical details.</summary>
internal static class InvoicePdf
{
    private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-NL");
    private static readonly Lazy<byte[]> Font = new(() =>
    {
        using var resource = typeof(InvoicePdf).Assembly.GetManifestResourceStream("Server.Data.Fonts.NotoSans-Regular.ttf")
            ?? throw new InvalidOperationException("The invoice PDF font is missing.");
        using var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        return buffer.ToArray();
    });

    public static byte[] Create(string number, DateOnly invoiceDate, DateOnly dueDate, string patientName, decimal amount,
        PaymentPlan? plan)
    {
        var document = new PdfDocumentBuilder();
        var font = document.AddTrueTypeFont(Font.Value);
        var page = document.AddPage(PageSize.A4);

        page.SetTextAndFillColor(25, 59, 104);
        page.AddText("De Zachte Heelmeesters", 13, new PdfPoint(54, 778), font);
        page.AddText("Patiëntnota", 32, new PdfPoint(54, 729), font);
        page.SetStrokeColor(168, 188, 212);
        page.DrawLine(new PdfPoint(54, 703), new PdfPoint(541, 703));
        page.ResetColor();

        page.AddText("Patiënt", 10, new PdfPoint(54, 667), font);
        var nameWidth = page.MeasureText(patientName, 15, new PdfPoint(0, 0), font).Last().GlyphRectangle.Right;
        var nameSize = nameWidth > 487 ? 15 * 487 / nameWidth : 15;
        page.AddText(patientName, nameSize, new PdfPoint(54, 644), font);

        page.AddText("Notanummer", 10, new PdfPoint(54, 598), font);
        page.AddText(number, 13, new PdfPoint(54, 576), font);
        page.AddText("Notadatum", 10, new PdfPoint(249, 598), font);
        page.AddText(invoiceDate.ToString("dd-MM-yyyy", Dutch), 13, new PdfPoint(249, 576), font);
        if (plan is null)
        {
            page.AddText("Vervaldatum", 10, new PdfPoint(411, 598), font);
            page.AddText(dueDate.ToString("dd-MM-yyyy", Dutch), 13, new PdfPoint(411, 576), font);
        }

        page.SetStrokeColor(168, 188, 212);
        page.DrawLine(new PdfPoint(54, 540), new PdfPoint(541, 540));
        page.SetTextAndFillColor(25, 59, 104);
        page.AddText("Totaal te betalen", 14, new PdfPoint(54, 509), font);
        page.AddText(amount.ToString("C", Dutch), 24, new PdfPoint(54, 473), font);
        if (plan is not null)
        {
            page.ResetColor();
            page.AddText("Betalingsregeling", 16, new PdfPoint(54, 424), font);
            page.AddText("U mag het resterende bedrag ook eerder in één keer betalen.", 11, new PdfPoint(54, 402), font);
            WriteSchedule(document, page, font, number, plan);
        }

        return document.Build();
    }

    private static void WriteSchedule(PdfDocumentBuilder document, PdfPageBuilder page,
        PdfDocumentBuilder.AddedFont font, string invoiceNumber, PaymentPlan plan)
    {
        const int rowHeight = 16;
        const int bottomMargin = 54;
        var headingY = 371;
        var installmentAmount = plan.InstallmentAmount.ToString("C", Dutch);
        for (var installment = 1; installment <= plan.NumberOfInstallments;)
        {
            page.AddText("Termijn", 11, new PdfPoint(54, headingY), font);
            page.AddText("Uiterlijk betalen op", 11, new PdfPoint(249, headingY), font);
            page.AddText("Bedrag", 11, new PdfPoint(411, headingY), font);
            for (var y = headingY - 21; y >= bottomMargin && installment <= plan.NumberOfInstallments; y -= rowHeight)
            {
                var date = plan.StartDate.AddMonths(installment);
                page.AddText(installment.ToString(Dutch), 11, new PdfPoint(54, y), font);
                page.AddText(date.ToString("dd-MM-yyyy", Dutch), 11, new PdfPoint(249, y), font);
                page.AddText(installmentAmount, 11, new PdfPoint(411, y), font);
                installment++;
            }

            if (installment <= plan.NumberOfInstallments)
            {
                page = document.AddPage(PageSize.A4);
                page.AddText($"Betalingsregeling bij {invoiceNumber} (vervolg)", 16, new PdfPoint(54, 778), font);
                headingY = 743;
            }
        }
    }
}
