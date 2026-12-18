using System.Net.Http;
using System.Net.Http.Headers;
using System.IO;

namespace Omega365Downloader.ApiClient
{
    public class OmegaFileService
    {
        private readonly OmegaApiClient _client;

        internal OmegaFileService(OmegaApiClient client)
        {
            _client = client;
        }

        /// <summary>
        /// Downloads a file by its file reference ID
        /// </summary>
        /// <param name="viewName">View name for the file download</param>
        /// <param name="filePrimKey">File reference ID</param>
        /// <param name="destinationPath">Full path where the file should be saved</param>
        /// <returns>True if download was successful</returns>
        public async Task<bool> DownloadFileAsync(string viewName, string filePrimKey, string destinationPath, CancellationToken cancellationToken = default)
        {
            try
            {
                var url = $"{_client.GetBaseUrl()}/api/file/download/{viewName}/{filePrimKey}";
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                var response = await _client.SendRequestAsync(request, cancellationToken);
                response.EnsureSuccessStatusCode();

                var directory = Path.GetDirectoryName(destinationPath);
                if (directory != null && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                using var fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None);
                await response.Content.CopyToAsync(fileStream, cancellationToken);

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error downloading file: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Uploads a file to the specified view
        /// </summary>
        /// <param name="viewName">View name for the upload</param>
        /// <param name="filePath">Path to the file to upload</param>
        /// <param name="additionalFields">Additional form fields to include</param>
        /// <returns>File reference ID if successful</returns>
        public async Task<string?> UploadFileAsync(string viewName, string filePath, Dictionary<string, string>? additionalFields = null, CancellationToken cancellationToken = default)
        {
            try
            {
                var url = $"{_client.GetBaseUrl()}/api/file/upload/{viewName}";
                using var form = new MultipartFormDataContent();

                using var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
                var fileName = Path.GetFileName(filePath);
                var fileContent = new StreamContent(fileStream);
                fileContent.Headers.ContentType = new MediaTypeHeaderValue(GetContentType(fileName));
                form.Add(fileContent, "File", fileName);

                if (additionalFields != null)
                {
                    foreach (var field in additionalFields)
                    {
                        form.Add(new StringContent(field.Value), field.Key);
                    }
                }

                var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
                var response = await _client.SendRequestAsync(request, cancellationToken);
                response.EnsureSuccessStatusCode();

                var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
                return responseContent.Trim('"');
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error uploading file: {ex.Message}");
                return null;
            }
        }

        private static string GetContentType(string fileName)
        {
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            return extension switch
            {
                ".pdf" => "application/pdf",
                ".doc" => "application/msword",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".xls" => "application/vnd.ms-excel",
                ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                ".png" => "image/png",
                ".jpg" => "image/jpeg",
                ".jpeg" => "image/jpeg",
                ".txt" => "text/plain",
                ".csv" => "text/csv",
                _ => "application/octet-stream"
            };
        }
    }
}