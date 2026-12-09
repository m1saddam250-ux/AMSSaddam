using CreativeAccountant.Core;
using System.Net.Http.Json;

namespace CreativeAccountant.Mobile;

public static class MobileAppState
{
    public static AccountingStore Store { get; private set; } = null!;
    public static AccountingEngine Engine { get; private set; } = null!;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };
    private static bool _syncing;

    public static void Initialize()
    {
        var root = FileSystem.AppDataDirectory;
        var databasePath = Path.Combine(root, "accounting-data.db");\n        var previousJsonPath = Path.Combine(root, "accounting-data.json");\n        if (!File.Exists(databasePath) && File.Exists(previousJsonPath)) File.Copy(previousJsonPath, databasePath);\n        Store = new AccountingStore(databasePath);
        Engine = new AccountingEngine(Path.Combine(root, "accounting-modules.json"));
    }

    public static void SetPair(string url, string key)
    {
        Preferences.Set("sync_url", url);
        Preferences.Set("sync_key", key);
    }

    public static async Task<string> SyncNowAsync()
    {
        if (_syncing) return "المزامنة جارية بالفعل.";
        var url = Preferences.Get("sync_url", "").Trim().TrimEnd('/');
        var key = Preferences.Get("sync_key", "").Trim();
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("أدخل عنوان الكمبيوتر ومفتاح الربط أولاً.");
        _syncing = true;
        try
        {
            using var upload = new HttpRequestMessage(HttpMethod.Post, url + "/sync");
            upload.Headers.Add("X-Sync-Key", key);
            upload.Content = JsonContent.Create(Store.ExportData());
            using var uploadResponse = await Http.SendAsync(upload);
            uploadResponse.EnsureSuccessStatusCode();

            using var download = new HttpRequestMessage(HttpMethod.Get, url + "/sync");
            download.Headers.Add("X-Sync-Key", key);
            using var downloadResponse = await Http.SendAsync(download);
            downloadResponse.EnsureSuccessStatusCode();
            var remote = await downloadResponse.Content.ReadFromJsonAsync<AccountingData>()
                ?? throw new InvalidOperationException("لم تصل بيانات الصناديق.");
            var addedMovements = Store.MergeData(remote);

            using var modulesUpload = new HttpRequestMessage(HttpMethod.Post, url + "/sync/modules");
            modulesUpload.Headers.Add("X-Sync-Key", key);
            modulesUpload.Content = JsonContent.Create(Engine.Export());
            using var modulesUploadResponse = await Http.SendAsync(modulesUpload);
            modulesUploadResponse.EnsureSuccessStatusCode();

            using var modulesDownload = new HttpRequestMessage(HttpMethod.Get, url + "/sync/modules");
            modulesDownload.Headers.Add("X-Sync-Key", key);
            using var modulesDownloadResponse = await Http.SendAsync(modulesDownload);
            modulesDownloadResponse.EnsureSuccessStatusCode();
            var remoteModules = await modulesDownloadResponse.Content.ReadFromJsonAsync<AccountingModuleData>()
                ?? throw new InvalidOperationException("لم تصل بيانات الحسابات.");
            var addedJournals = Engine.Merge(remoteModules);
            return $"اكتملت المزامنة. الحركات الجديدة: {addedMovements}، القيود الجديدة: {addedJournals}.";
        }
        finally { _syncing = false; }
    }
}