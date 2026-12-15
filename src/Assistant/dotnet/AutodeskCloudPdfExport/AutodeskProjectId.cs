using System;

namespace AutodeskCloudPdfExport;

public class AutodeskProjectId
{
    public AutodeskProjectId(string projectId)
    {
        if (projectId.StartsWith("b."))
        {
            DataManagementId = projectId;
            AccId = "b." + projectId[2..];
        }
        else
        {
            DataManagementId = "b." + projectId;
            AccId = projectId;
        }
    }

    public string DataManagementId { get; }
    public string AccId { get; }
}
