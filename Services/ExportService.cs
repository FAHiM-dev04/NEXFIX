
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace NEXFIX.Services
{
    public sealed class ExportService
    {
        // ========================================
        // EXCEL EXPORT
        // ========================================

        public byte[] GenerateExcel(
            string reportTitle,
            string sheetName,
            string companyName,
            IReadOnlyList<string> headers,
            IReadOnlyList<IReadOnlyList<string>> rows)
        {
            ValidateExportData(headers, rows);

            using var workbook = new XLWorkbook();

            var worksheet = workbook.Worksheets.Add(
                string.IsNullOrWhiteSpace(sheetName)
                    ? "Report"
                    : sheetName);

            int columnCount = headers.Count;
            int headerRow = 5;
            int firstDataRow = headerRow + 1;

            // Report title
            worksheet.Cell(1, 1).Value = reportTitle;
            worksheet.Range(1, 1, 1, columnCount).Merge();

            worksheet.Cell(1, 1).Style.Font.Bold = true;
            worksheet.Cell(1, 1).Style.Font.FontSize = 18;
            worksheet.Cell(1, 1).Style.Font.FontColor =
                XLColor.FromHtml("#17365D");

            // Company name
            worksheet.Cell(2, 1).Value = companyName;
            worksheet.Range(2, 1, 2, columnCount).Merge();

            worksheet.Cell(2, 1).Style.Font.Bold = true;
            worksheet.Cell(2, 1).Style.Font.FontSize = 12;

            // Generated date
            worksheet.Cell(3, 1).Value =
                $"Generated: {DateTime.Now:dd MMM yyyy, hh:mm tt}";

            worksheet.Range(3, 1, 3, columnCount).Merge();

            worksheet.Cell(3, 1).Style.Font.Italic = true;
            worksheet.Cell(3, 1).Style.Font.FontColor = XLColor.Gray;

            // Column headings
            for (int column = 0; column < columnCount; column++)
            {
                worksheet.Cell(headerRow, column + 1).Value =
                    headers[column];
            }

            var headerRange = worksheet.Range(
                headerRow,
                1,
                headerRow,
                columnCount);

            headerRange.Style.Font.Bold = true;
            headerRange.Style.Font.FontColor = XLColor.White;
            headerRange.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#17365D");

            headerRange.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            headerRange.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;

            headerRange.Style.Border.OutsideBorder =
                XLBorderStyleValues.Thin;

            // Data rows
            for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
            {
                for (int columnIndex = 0;
                     columnIndex < columnCount;
                     columnIndex++)
                {
                    string value =
                        columnIndex < rows[rowIndex].Count
                            ? rows[rowIndex][columnIndex] ?? ""
                            : "";

                    worksheet.Cell(
                        firstDataRow + rowIndex,
                        columnIndex + 1).Value = value;
                }
            }

            int lastRow = Math.Max(
                headerRow,
                firstDataRow + rows.Count - 1);

            var dataRange = worksheet.Range(
                headerRow,
                1,
                lastRow,
                columnCount);

            dataRange.Style.Border.OutsideBorder =
                XLBorderStyleValues.Thin;

            dataRange.Style.Border.InsideBorder =
                XLBorderStyleValues.Thin;

            dataRange.Style.Border.InsideBorderColor =
                XLColor.FromHtml("#D9E2F3");

            // Alternate row colors
            for (int row = firstDataRow; row <= lastRow; row++)
            {
                if ((row - firstDataRow) % 2 == 1)
                {
                    worksheet.Range(
                        row,
                        1,
                        row,
                        columnCount)
                        .Style.Fill.BackgroundColor =
                            XLColor.FromHtml("#F2F6FC");
                }
            }

            // Table usability
            worksheet.Range(
                headerRow,
                1,
                lastRow,
                columnCount).SetAutoFilter();

            worksheet.SheetView.FreezeRows(headerRow);

            worksheet.Columns(1, columnCount).AdjustToContents();

            foreach (var column in worksheet.Columns(1, columnCount))
            {
                if (column.Width > 45)
                {
                    column.Width = 45;
                }
            }

            worksheet.Style.Font.FontName = "Arial";
            worksheet.Style.Font.FontSize = 10;

            using var stream = new MemoryStream();

            workbook.SaveAs(stream);

            return stream.ToArray();
        }

        // ========================================
        // PDF EXPORT
        // ========================================

        public byte[] GeneratePdf(
            string reportTitle,
            string companyName,
            IReadOnlyList<string> headers,
            IReadOnlyList<IReadOnlyList<string>> rows)
        {
            ValidateExportData(headers, rows);

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(25);

                    // IMPORTANT:
                    // Lato is already registered by QuestPDF.
                    // Do not use Arial here.
                    page.DefaultTextStyle(style =>
                        style.FontFamily("Lato").FontSize(8));

                    // Header
                    page.Header().Column(column =>
                    {
                        column.Item()
                            .Text(reportTitle)
                            .FontSize(18)
                            .Bold()
                            .FontColor("#17365D");

                        column.Item()
                            .Text(companyName)
                            .FontSize(11)
                            .SemiBold();

                        column.Item()
                            .Text(
                                $"Generated: {DateTime.Now:dd MMM yyyy, hh:mm tt}")
                            .FontSize(8)
                            .FontColor(Colors.Grey.Darken1);
                    });

                    // Report table
                    page.Content()
                        .PaddingVertical(12)
                        .Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                for (int i = 0; i < headers.Count; i++)
                                {
                                    columns.RelativeColumn();
                                }
                            });

                            // Repeated table header on new pages
                            table.Header(header =>
                            {
                                foreach (string heading in headers)
                                {
                                    header.Cell()
                                        .Element(HeaderCellStyle)
                                        .Text(heading);
                                }
                            });

                            // Table data
                            foreach (var row in rows)
                            {
                                for (int column = 0;
                                     column < headers.Count;
                                     column++)
                                {
                                    string value =
                                        column < row.Count
                                            ? row[column] ?? ""
                                            : "";

                                    table.Cell()
                                        .Element(BodyCellStyle)
                                        .Text(value);
                                }
                            }
                        });

                    // Footer with page numbers
                    page.Footer()
                        .AlignCenter()
                        .Text(text =>
                        {
                            text.Span("Page ");
                            text.CurrentPageNumber();
                            text.Span(" of ");
                            text.TotalPages();
                        });
                });
            });

            return document.GeneratePdf();
        }

        // ========================================
        // PDF TABLE STYLES
        // ========================================

        private static IContainer HeaderCellStyle(IContainer container)
        {
            return container
                .Background("#17365D")
                .Padding(5)
                .DefaultTextStyle(style =>
                    style.FontColor(Colors.White).Bold());
        }

        private static IContainer BodyCellStyle(IContainer container)
        {
            return container
                .BorderBottom(0.5f)
                .BorderColor("#D9E2F3")
                .Padding(5);
        }

        // ========================================
        // VALIDATION
        // ========================================

        private static void ValidateExportData(
            IReadOnlyList<string> headers,
            IReadOnlyList<IReadOnlyList<string>> rows)
        {
            if (headers == null || headers.Count == 0)
            {
                throw new ArgumentException(
                    "At least one column heading is required.",
                    nameof(headers));
            }

            if (rows == null)
            {
                throw new ArgumentNullException(nameof(rows));
            }
        }
    }
}
