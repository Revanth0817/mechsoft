using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MechSoft.Web.UiTests.Fixtures;

/// <summary>
/// Crafted HTTP requests with the real antiforgery cookie and token (API tests). It is a plain HttpClient with a
/// cookie jar that never follows redirects, so a 302 after a successful save and a 400 are both visible.
/// </summary>
public sealed class ApiClient : IDisposable
{
    private readonly HttpClient _http;

    public ApiClient()
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = true, CookieContainer = new CookieContainer() };
        _http = new HttpClient(handler) { BaseAddress = new Uri(TestConfig.BaseUrl + "/"), Timeout = TimeSpan.FromMinutes(2) };
    }

    public void Dispose() => _http.Dispose();

    /// <summary>GETs a page (this sets the antiforgery cookie) and returns the token written into it.</summary>
    public async Task<string> TokenAsync(string pagePath)
    {
        var html = await _http.GetStringAsync(pagePath.TrimStart('/'));
        var tag = Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*>");
        if (!tag.Success) throw new InvalidOperationException("No antiforgery token found on " + pagePath);
        var value = Regex.Match(tag.Value, "value=\"([^\"]*)\"");
        if (!value.Success) throw new InvalidOperationException("Antiforgery token tag has no value on " + pagePath);
        return WebUtility.HtmlDecode(value.Groups[1].Value);
    }

    public Task<HttpResponseMessage> PostFormAsync(string url, IEnumerable<KeyValuePair<string, string>> fields) =>
        _http.PostAsync(url.TrimStart('/'), new FormUrlEncodedContent(fields));

    public Task<HttpResponseMessage> UpdateStockAsync(string? token, string id, string stock, string status, string? version)
    {
        var f = new List<KeyValuePair<string, string>>
        {
            new("id", id), new("stock", stock), new("status", status),
        };
        if (version is not null) f.Add(new("version", version));
        if (token is not null) f.Add(new("__RequestVerificationToken", token));
        return PostFormAsync("/Inventory?handler=UpdateStock", f);
    }

    /// <summary>Create (id == null) or update a part. The token is added unless it is null.</summary>
    public Task<HttpResponseMessage> SavePartAsync(string? token, PartData part, string? updateId = null, string? version = null,
        params (string Name, string Value)[] extraFields)
    {
        var fields = part.ToFormFields();
        foreach (var (n, v) in extraFields) fields.Add(new(n, v));
        if (token is not null) fields.Add(new("__RequestVerificationToken", token));
        var url = updateId is null
            ? "/Products?handler=Create"
            : $"/Products?handler=Update&id={Uri.EscapeDataString(updateId)}" + (version is null ? "" : $"&version={Uri.EscapeDataString(version)}");
        return PostFormAsync(url, fields);
    }

    public Task<HttpResponseMessage> PostPhotoAsync(string? token, string id, byte[] bytes, string contentType)
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        content.Add(file, "photo", "photo.jpg");
        if (token is not null) content.Add(new StringContent(token), "__RequestVerificationToken");
        return _http.PostAsync($"Products?handler=UploadPhoto&id={Uri.EscapeDataString(id)}", content);
    }

    public Task<HttpResponseMessage> RemovePhotoAsync(string? token, string id)
    {
        var f = new List<KeyValuePair<string, string>>();
        if (token is not null) f.Add(new("__RequestVerificationToken", token));
        return PostFormAsync($"/Products?handler=RemovePhoto&id={Uri.EscapeDataString(id)}", f);
    }

    public Task<HttpResponseMessage> GetAsync(string url) => _http.GetAsync(url.TrimStart('/'));

    /// <summary>Follows a 302 once, keeping the cookies (TempData messages arrive on that page).</summary>
    public async Task<string> FollowRedirectBodyAsync(HttpResponseMessage redirect)
    {
        var location = redirect.Headers.Location ?? throw new InvalidOperationException("The response has no Location header.");
        var res = await _http.GetAsync(location.IsAbsoluteUri ? location.PathAndQuery.TrimStart('/') : location.OriginalString.TrimStart('/'));
        return await res.Content.ReadAsStringAsync();
    }

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage res)
    {
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }
}
