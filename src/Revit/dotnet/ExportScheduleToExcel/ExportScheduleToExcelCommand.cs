using System.IO;
using ClosedXML.Excel;

namespace ExportScheduleToExcel;

public class ExportScheduleToExcelCommand : IRevitExtension<ExportScheduleToExcelArgs>
{
    public IExtensionResult Run(IRevitExtensionContext context, ExportScheduleToExcelArgs args, CancellationToken cancellationToken)
    {
        var document = context.UIApplication.ActiveUIDocument?.Document;

        if (document is null)
            return Result.Text.Failed("Revit has no active model open");

        if (string.IsNullOrEmpty(args.DestinationDirectory))
            return Result.Text.Failed("Destination directory field can not be empty");

        if (args.Schedules is null || !args.Schedules.Any())
            return Result.Text.Failed("No schedule selected");

        var selectedScheduleIds = args.Schedules
            .Select(ScheduleSelection.GetId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.Ordinal);

        if (selectedScheduleIds.Count == 0)
            return Result.Text.Failed("No valid schedule selected");

        if(!Directory.Exists(args.DestinationDirectory))
            Directory.CreateDirectory(args.DestinationDirectory);

        var schedules = new FilteredElementCollector(document).OfClass(typeof(ViewSchedule)).OfType<ViewSchedule>().GetEnumerator();

        var exportedSchedulesCount  = 0;
        string? lastError = null;

        while (schedules.MoveNext())
        {
            var schedule = schedules.Current;
            if (!selectedScheduleIds.Contains(schedule.Id.ToString()))
                continue;
            var (isExportComplete, exceptionMessage) = ExportToExcel(args, schedule);
            if(isExportComplete)
                exportedSchedulesCount++;
            else if (!string.IsNullOrEmpty(exceptionMessage))
                lastError = exceptionMessage;
        }

        if(exportedSchedulesCount == 0)
            return Result.Text.Failed($"No schedule exported.\n{lastError}");

        return Result.Text.Succeeded($"{exportedSchedulesCount} schedules exported");
    }

    private (bool Success, string? ExceptionMessage) ExportToExcel(ExportScheduleToExcelArgs args, ViewSchedule schedule)
    {
        try
        {
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Schedule Data");

            int currentRow = 1;

            if (args.ExportTitle)
            {
                worksheet.Cell(currentRow, 1).Value = schedule.Name;
                worksheet.Range(currentRow, 1, currentRow, 3).Merge().Style.Font.Bold = true;
                currentRow++;
            }

            var tableData = schedule.GetTableData();
            var sectionData = tableData.GetSectionData(SectionType.Body);

            for (int row = 0; row < sectionData.NumberOfRows; row++)
            {
                for (int col = 0; col < sectionData.NumberOfColumns; col++)
                {
                    string cellValue = schedule.GetCellText(SectionType.Body, row, col);
                    worksheet.Cell(currentRow, col + 1).Value = cellValue;
                }
                currentRow++;
            }

            string filePath = $"{args.DestinationDirectory}\\{schedule.Name}.xlsx";
            workbook.SaveAs(filePath);

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }
}
