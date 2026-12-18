using System.Text.Json.Serialization;

namespace Omega365Downloader.ApiClient
{
    public class OmegaApiResponse<T>
    {
        [JsonPropertyName("success")]
        public T Success { get; set; } = default!;
    }

    public class OmegaFileInfo
    {
        public required int Id { get; set; }
        public string? PrimKey { get; set; }
        public string? Name { get; set; }
        public string? FileName { get; set; }
        public long? FileSize { get; set; }
        public string? Title { get; set; }
        public string? FileRef { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public string? Extension { get; set; }
        public string? Revision { get; set; }
        public string? Status { get; set; }

        public override string ToString()
        {
            return $"{Name} ({FileName}) - {FileSize} bytes, Rev: {Revision}";
        }
    }

    public class OmegaSearchCriteria
    {
        /// <summary>
        /// View name to search in
        /// </summary>
        public string ViewName { get; set; } = string.Empty;

        /// <summary>
        /// File name pattern to search for
        /// </summary>
        public string? NamePattern { get; set; }

        /// <summary>
        /// Filter by file extension (e.g., "pdf", "xlsx")
        /// </summary>
        public string? FileExtension { get; set; }

        /// <summary>
        /// Files created after this date
        /// </summary>
        public DateTime? CreatedAfter { get; set; }

        /// <summary>
        /// Files created before this date
        /// </summary>
        public DateTime? CreatedBefore { get; set; }

        /// <summary>
        /// Maximum number of results to return
        /// </summary>
        public int MaxResults { get; set; } = -1; // Default to no limit

        /// <summary>
        /// Custom where clause to append to the query
        /// </summary>
        public string? CustomWhereClause { get; set; }
    }
}