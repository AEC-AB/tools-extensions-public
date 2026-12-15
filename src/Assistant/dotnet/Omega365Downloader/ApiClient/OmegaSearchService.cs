using System.Text.Json;

namespace Omega365Downloader.ApiClient
{
    public class OmegaSearchService
    {
        private readonly OmegaApiClient _client;

        internal OmegaSearchService(OmegaApiClient client)
        {
            _client = client;
        }

        /// <summary>
        /// Searches for files using advanced criteria
        /// </summary>
        public async Task<List<OmegaFileInfo>> SearchFilesAsync(OmegaSearchCriteria searchCriteria, CancellationToken cancellationToken = default)
        {
            var whereClauseBuilder = new List<string> { "IsLatest = 1 AND Deleted IS NULL" };

            if (!string.IsNullOrWhiteSpace(searchCriteria.NamePattern))
            {
                whereClauseBuilder.Add($"[Name] LIKE '%{searchCriteria.NamePattern}%'");
            }

            if (!string.IsNullOrWhiteSpace(searchCriteria.FileExtension))
            {
                var extension = searchCriteria.FileExtension.TrimStart('.');
                whereClauseBuilder.Add($"[Extension] = '{extension}'");
            }

            if (searchCriteria.CreatedAfter.HasValue)
            {
                var dateStr = searchCriteria.CreatedAfter.Value.ToString("yyyy-MM-dd");
                whereClauseBuilder.Add($"[Created] >= '{dateStr}'");
            }

            if (searchCriteria.CreatedBefore.HasValue)
            {
                var dateStr = searchCriteria.CreatedBefore.Value.ToString("yyyy-MM-dd");
                whereClauseBuilder.Add($"[Created] <= '{dateStr}'");
            }

            if (!string.IsNullOrWhiteSpace(searchCriteria.CustomWhereClause))
            {
                whereClauseBuilder.Add($"({searchCriteria.CustomWhereClause})");
            }

            var payload = new
            {
                operation = "retrieve",
                viewName = searchCriteria.ViewName,
                maxRecords = searchCriteria.MaxResults,
                whereClause = string.Join(" AND ", whereClauseBuilder),
                fields = new[]
                {
                    new { name = "ID" },
                    new { name = "PrimKey" },
                    new { name = "Name" },
                    new { name = "FileName" },
                    new { name = "FileSize" },
                    new { name = "Title" },
                    new { name = "FileRef" },
                    new { name = "Created" },
                    new { name = "Updated" },
                    new { name = "Extension" },
                    new { name = "Rev" },
                    new { name = "Status" }
                }
            };

            var response = await _client.ExecuteDataRequestAsync<OmegaApiResponse<List<OmegaFileInfo>>>(payload, cancellationToken);
            if (response is null)
                throw new Exception("Failed to retrieve data from Omega API.");

            return response.Success;
        }

        /// <summary>
        /// Gets detailed information about a specific file by its ID
        /// </summary>
        public async Task<OmegaFileInfo?> GetFileDetailsAsync(string viewName, string fileId, CancellationToken cancellationToken = default)
        {
            var payload = new
            {
                operation = "retrieve",
                viewName = viewName,
                maxRecords = 1,
                whereClause = $"ID = '{fileId}' AND IsLatest = 1 AND Deleted IS NULL",
                fields = new[]
                {
                    new { name = "ID" },
                    new { name = "PrimKey" },
                    new { name = "Name" },
                    new { name = "FileName" },
                    new { name = "FileSize" },
                    new { name = "Title" },
                    new { name = "FileRef" },
                    new { name = "Created" },
                    new { name = "Updated" },
                    new { name = "Extension" },
                    new { name = "Rev" },
                    new { name = "Status" }
                }
            };

            var response = await _client.ExecuteDataRequestAsync<OmegaApiResponse<OmegaFileInfo>>(payload, cancellationToken);
            if (response is null)
                throw new Exception("Failed to retrieve data from Omega API.");

            return response.Success;
        }
    }
}