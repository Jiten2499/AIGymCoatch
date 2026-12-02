using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LifeFitAI.Application.Storage;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Infrastructure.Storage;

public sealed class GoogleDriveApiClient : IGoogleDriveApiClient
{
    private readonly IHttpClientFactory _httpClientFactory;

    public GoogleDriveApiClient(IHttpClientFactory httpClientFactory) => _httpClientFactory = httpClientFactory;

    public async Task<Result<(string Email, string? DisplayName)>> GetAccountAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var request = Authenticated(HttpMethod.Get, "https://www.googleapis.com/drive/v3/about?fields=user(displayName,emailAddress)", accessToken);
        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<(string, string?)>(MapDriveError(response.StatusCode));
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        var user = document.RootElement.GetProperty("user");
        var email = user.GetProperty("emailAddress").GetString();
        if (string.IsNullOrWhiteSpace(email))
        {
            return Result.Failure<(string, string?)>(StorageErrors.ProviderUnavailable);
        }

        return Result.Success((email, user.TryGetProperty("displayName", out var name) ? name.GetString() : null));
    }

    public async Task<Result<GoogleDriveFolderIds>> EnsureLifeFitFoldersAsync(string accessToken, CancellationToken cancellationToken)
    {
        var root = await EnsureFolderAsync(accessToken, "LifeFit", null, cancellationToken).ConfigureAwait(false);
        if (root.IsFailure)
        {
            return Result.Failure<GoogleDriveFolderIds>(root.Error);
        }

        var members = await EnsureFolderAsync(accessToken, "Members", root.Value, cancellationToken).ConfigureAwait(false);
        if (members.IsFailure)
        {
            return Result.Failure<GoogleDriveFolderIds>(members.Error);
        }

        var communications = await EnsureFolderAsync(accessToken, "Communications", root.Value, cancellationToken).ConfigureAwait(false);
        if (communications.IsFailure)
        {
            return Result.Failure<GoogleDriveFolderIds>(communications.Error);
        }

        var gym = await EnsureFolderAsync(accessToken, "Gym", root.Value, cancellationToken).ConfigureAwait(false);
        if (gym.IsFailure)
        {
            return Result.Failure<GoogleDriveFolderIds>(gym.Error);
        }

        var other = await EnsureFolderAsync(accessToken, "Other", root.Value, cancellationToken).ConfigureAwait(false);
        if (other.IsFailure)
        {
            return Result.Failure<GoogleDriveFolderIds>(other.Error);
        }

        return Result.Success(new GoogleDriveFolderIds(root.Value, members.Value, communications.Value, gym.Value, other.Value));
    }

    public async Task<Result> ValidateFolderAsync(string accessToken, string folderId, CancellationToken cancellationToken)
    {
        using var request = Authenticated(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{Uri.EscapeDataString(folderId)}?fields=id,mimeType,trashed", accessToken);
        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure(MapDriveError(response.StatusCode));
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        if (document.RootElement.TryGetProperty("trashed", out var trashed) && trashed.GetBoolean())
        {
            return Result.Failure(StorageErrors.NotConnected);
        }

        return Result.Success();
    }

    public async Task<Result<GoogleDriveFolder>> DescribeFolderAsync(string accessToken, string folderId, CancellationToken cancellationToken)
    {
        using var request = Authenticated(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{Uri.EscapeDataString(folderId)}?fields=id,name,mimeType,trashed", accessToken);
        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<GoogleDriveFolder>(MapDriveError(response.StatusCode));
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        return ReadFolder(document.RootElement);
    }

    public async Task<Result<IReadOnlyList<GoogleDriveFolder>>> ListChildFoldersAsync(string accessToken, string parentId, CancellationToken cancellationToken)
    {
        var query = $"'{parentId}' in parents and mimeType = 'application/vnd.google-apps.folder' and trashed = false";
        using var request = Authenticated(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files?q={Uri.EscapeDataString(query)}&fields=files(id,name,mimeType,trashed)&pageSize=50&orderBy=name", accessToken);
        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<GoogleDriveFolder>>(MapDriveError(response.StatusCode));
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        var folders = new List<GoogleDriveFolder>();
        if (document.RootElement.TryGetProperty("files", out var files))
        {
            foreach (var file in files.EnumerateArray())
            {
                var folder = ReadFolder(file);
                if (folder.IsSuccess)
                {
                    folders.Add(folder.Value);
                }
            }
        }

        return Result.Success<IReadOnlyList<GoogleDriveFolder>>(folders);
    }

    private static Result<GoogleDriveFolder> ReadFolder(JsonElement element)
    {
        var id = element.TryGetProperty("id", out var idNode) ? idNode.GetString() : null;
        var name = element.TryGetProperty("name", out var nameNode) ? nameNode.GetString() : null;
        var mime = element.TryGetProperty("mimeType", out var mimeNode) ? mimeNode.GetString() : null;
        var trashed = element.TryGetProperty("trashed", out var trashedNode) && trashedNode.ValueKind == JsonValueKind.True;
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) || trashed || mime != "application/vnd.google-apps.folder")
        {
            return Result.Failure<GoogleDriveFolder>(StorageErrors.InvalidState);
        }

        return Result.Success(new GoogleDriveFolder(id, name));
    }

    public async Task<Result<GoogleDriveUploadedFile>> UploadAsync(
        string accessToken,
        string parentFolderId,
        string fileName,
        string contentType,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken)
    {
        await using var stream = new MemoryStream(content.ToArray(), writable: false);
        return await UploadFromStreamAsync(accessToken, parentFolderId, fileName, contentType, stream, content.Length, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Result<GoogleDriveUploadedFile>> UploadFromStreamAsync(
        string accessToken,
        string parentFolderId,
        string fileName,
        string contentType,
        Stream content,
        long contentLength,
        CancellationToken cancellationToken)
    {
        var metadata = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["name"] = fileName,
            ["parents"] = new[] { parentFolderId },
        });

        using var initiate = Authenticated(HttpMethod.Post, "https://www.googleapis.com/upload/drive/v3/files?uploadType=resumable&fields=id,name,size,parents", accessToken);
        initiate.Content = new StringContent(metadata, Encoding.UTF8, "application/json");
        initiate.Headers.TryAddWithoutValidation("X-Upload-Content-Type", contentType);
        initiate.Headers.TryAddWithoutValidation("X-Upload-Content-Length", contentLength.ToString());
        using var initiated = await SendAsync(initiate, cancellationToken).ConfigureAwait(false);
        if (!initiated.IsSuccessStatusCode)
        {
            return Result.Failure<GoogleDriveUploadedFile>(await MapDriveErrorAsync(initiated, StorageErrors.UploadFailed, cancellationToken).ConfigureAwait(false));
        }

        var uploadUrl = initiated.Headers.Location?.ToString();
        if (string.IsNullOrWhiteSpace(uploadUrl))
        {
            return Result.Failure<GoogleDriveUploadedFile>(StorageErrors.UploadFailed);
        }

        using var upload = Authenticated(HttpMethod.Put, uploadUrl, accessToken);
        upload.Content = new StreamContent(content);
        upload.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        upload.Content.Headers.ContentLength = contentLength;
        using var uploaded = await SendAsync(upload, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
        if (!uploaded.IsSuccessStatusCode)
        {
            return Result.Failure<GoogleDriveUploadedFile>(await MapDriveErrorAsync(uploaded, StorageErrors.UploadFailed, cancellationToken).ConfigureAwait(false));
        }

        using var document = JsonDocument.Parse(await uploaded.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        var id = document.RootElement.GetProperty("id").GetString();
        if (string.IsNullOrWhiteSpace(id))
        {
            return Result.Failure<GoogleDriveUploadedFile>(StorageErrors.UploadFailed);
        }

        var size = document.RootElement.TryGetProperty("size", out var sizeNode) && long.TryParse(sizeNode.GetString(), out var parsed)
            ? parsed
            : contentLength;
        return Result.Success(new GoogleDriveUploadedFile(id, parentFolderId, fileName, size));
    }

    public async Task<Result<string>> EnsureNestedFolderAsync(
        string accessToken,
        string parentFolderId,
        IReadOnlyList<string> pathSegments,
        CancellationToken cancellationToken)
    {
        var current = parentFolderId;
        foreach (var segment in pathSegments)
        {
            var name = segment.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var folder = await EnsureFolderAsync(accessToken, name, current, cancellationToken).ConfigureAwait(false);
            if (folder.IsFailure)
            {
                return folder;
            }

            current = folder.Value;
        }

        return Result.Success(current);
    }

    public async Task<Result<byte[]>> DownloadAsync(string accessToken, string externalFileId, CancellationToken cancellationToken)
    {
        var opened = await OpenDownloadAsync(accessToken, externalFileId, rangeHeader: null, cancellationToken).ConfigureAwait(false);
        if (opened.IsFailure)
        {
            return Result.Failure<byte[]>(opened.Error);
        }

        await using var stream = opened.Value;
        await using var buffer = new MemoryStream();
        await stream.Content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        return Result.Success(buffer.ToArray());
    }

    public async Task<Result<GoogleDriveDownloadStream>> OpenDownloadAsync(
        string accessToken,
        string externalFileId,
        string? rangeHeader,
        CancellationToken cancellationToken)
    {
        using var request = Authenticated(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{Uri.EscapeDataString(externalFileId)}?alt=media", accessToken);
        if (!string.IsNullOrWhiteSpace(rangeHeader))
        {
            request.Headers.TryAddWithoutValidation("Range", rangeHeader);
        }

        var response = await SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.OK or HttpStatusCode.PartialContent or HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            return Result.Success(new GoogleDriveDownloadStream { Response = response });
        }

        var mapped = await MapDriveErrorAsync(response, StorageErrors.DownloadFailed, cancellationToken).ConfigureAwait(false);
        response.Dispose();
        return Result.Failure<GoogleDriveDownloadStream>(mapped);
    }

    public async Task<Result> DeleteAsync(string accessToken, string externalFileId, CancellationToken cancellationToken)
    {
        using var request = Authenticated(HttpMethod.Delete, $"https://www.googleapis.com/drive/v3/files/{Uri.EscapeDataString(externalFileId)}", accessToken);
        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        return response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NotFound
            ? Result.Success()
            : Result.Failure(MapDriveError(response.StatusCode, StorageErrors.DeleteFailed));
    }

    public async Task<Result<(string FileName, string ContentType, long FileSize)>> GetMetadataAsync(
        string accessToken,
        string externalFileId,
        CancellationToken cancellationToken)
    {
        using var request = Authenticated(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{Uri.EscapeDataString(externalFileId)}?fields=name,mimeType,size", accessToken);
        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<(string, string, long)>(MapDriveError(response.StatusCode));
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        var name = document.RootElement.GetProperty("name").GetString() ?? "file";
        var mime = document.RootElement.TryGetProperty("mimeType", out var mimeNode) ? mimeNode.GetString() ?? "application/octet-stream" : "application/octet-stream";
        var size = document.RootElement.TryGetProperty("size", out var sizeNode) && long.TryParse(sizeNode.GetString(), out var parsed) ? parsed : 0;
        return Result.Success((name, mime, size));
    }

    private async Task<Result<string>> EnsureFolderAsync(string accessToken, string name, string? parentId, CancellationToken cancellationToken)
    {
        var query = $"name = '{name.Replace("'", "\\'", StringComparison.Ordinal)}' and mimeType = 'application/vnd.google-apps.folder' and trashed = false";
        if (!string.IsNullOrWhiteSpace(parentId))
        {
            query += $" and '{parentId}' in parents";
        }

        using var listRequest = Authenticated(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files?q={Uri.EscapeDataString(query)}&fields=files(id,name)&pageSize=1", accessToken);
        using var listResponse = await SendAsync(listRequest, cancellationToken).ConfigureAwait(false);
        if (!listResponse.IsSuccessStatusCode)
        {
            return Result.Failure<string>(await MapDriveErrorAsync(listResponse, null, cancellationToken).ConfigureAwait(false));
        }

        using var listDocument = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        if (listDocument.RootElement.TryGetProperty("files", out var files) && files.GetArrayLength() > 0)
        {
            var existing = files[0].GetProperty("id").GetString();
            if (!string.IsNullOrWhiteSpace(existing))
            {
                return Result.Success(existing);
            }
        }

        var metadata = new Dictionary<string, object>
        {
            ["name"] = name,
            ["mimeType"] = "application/vnd.google-apps.folder",
        };
        if (!string.IsNullOrWhiteSpace(parentId))
        {
            metadata["parents"] = new[] { parentId };
        }

        using var createRequest = Authenticated(HttpMethod.Post, "https://www.googleapis.com/drive/v3/files?fields=id", accessToken);
        createRequest.Content = new StringContent(JsonSerializer.Serialize(metadata), Encoding.UTF8, "application/json");
        using var createResponse = await SendAsync(createRequest, cancellationToken).ConfigureAwait(false);
        if (!createResponse.IsSuccessStatusCode)
        {
            return Result.Failure<string>(await MapDriveErrorAsync(createResponse, null, cancellationToken).ConfigureAwait(false));
        }

        using var created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        var id = created.RootElement.GetProperty("id").GetString();
        return string.IsNullOrWhiteSpace(id)
            ? Result.Failure<string>(StorageErrors.ProviderUnavailable)
            : Result.Success(id);
    }

    private Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);

    private async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        HttpCompletionOption completionOption,
        CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient("google-drive");
        return await client.SendAsync(request, completionOption, cancellationToken).ConfigureAwait(false);
    }

    private static HttpRequestMessage Authenticated(HttpMethod method, string url, string accessToken)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    private static async Task<Error> MapDriveErrorAsync(HttpResponseMessage response, Error? fallback, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var reason = ReadGoogleError(body);
        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => StorageErrors.OAuthRevoked,
            HttpStatusCode.Forbidden => MapForbidden(reason),
            HttpStatusCode.TooManyRequests => StorageErrors.ProviderUnavailable,
            HttpStatusCode.NotFound => StorageErrors.NotFound,
            _ => fallback ?? (string.IsNullOrWhiteSpace(reason)
                ? StorageErrors.ProviderUnavailable
                : new Error(StorageErrors.ProviderUnavailable.Code, $"Google Drive request failed ({reason}).")),
        };
    }

    private static Error MapDriveError(HttpStatusCode status, Error? fallback = null) =>
        status switch
        {
            HttpStatusCode.Unauthorized => StorageErrors.OAuthRevoked,
            HttpStatusCode.Forbidden => StorageErrors.AccessDenied,
            HttpStatusCode.TooManyRequests => StorageErrors.ProviderUnavailable,
            HttpStatusCode.NotFound => StorageErrors.NotFound,
            _ => fallback ?? StorageErrors.ProviderUnavailable,
        };

    private static Error MapForbidden(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return StorageErrors.AccessDenied;
        }

        if (reason.Contains("quota", StringComparison.OrdinalIgnoreCase)
            || reason.Contains("storageQuotaExceeded", StringComparison.OrdinalIgnoreCase))
        {
            return new Error(
                StorageErrors.AccessDenied.Code,
                "The connected Google account is out of Drive storage. Free space in that Google account (or connect a different account), then retry the upload.");
        }

        return new Error(
            StorageErrors.AccessDenied.Code,
            $"Google Drive denied this operation ({reason}).");
    }

    private static string? ReadGoogleError(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var error))
            {
                if (error.ValueKind == JsonValueKind.Object)
                {
                    if (error.TryGetProperty("errors", out var errors)
                        && errors.ValueKind == JsonValueKind.Array
                        && errors.GetArrayLength() > 0
                        && errors[0].TryGetProperty("reason", out var reasonCode)
                        && reasonCode.GetString() is { Length: > 0 } code)
                    {
                        if (error.TryGetProperty("message", out var message) && message.GetString() is { Length: > 0 } text)
                        {
                            return $"{code}: {text}";
                        }

                        return code;
                    }

                    if (error.TryGetProperty("message", out var onlyMessage) && onlyMessage.GetString() is { Length: > 0 } onlyText)
                    {
                        return onlyText;
                    }
                }

                return error.GetString();
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }
}
