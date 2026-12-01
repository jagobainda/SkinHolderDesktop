using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface ISessionStorage
{
    public string? GetLastUsername();
    public string? GetRefreshToken();
    public void Save(string username, string? refreshToken);
    public void ClearRefreshToken();
    public void ClearAll();
    public void DeleteLegacyCredentialsFile();
}

public class SessionStorage(JsonSerializerOptions jsonOptions) : ISessionStorage
{
    private readonly Lock _fileLock = new();
    private readonly string _sessionFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SkinHolder",
        "session.json");

    public string? GetLastUsername()
    {
        lock (_fileLock)
        {
            return Load()?.LastUsername;
        }
    }

    public string? GetRefreshToken()
    {
        lock (_fileLock)
        {
            var protectedToken = Load()?.ProtectedRefreshToken;
            if (string.IsNullOrWhiteSpace(protectedToken)) return null;

            try
            {
                var encryptedBytes = Convert.FromBase64String(protectedToken);
                var plainBytes = ProtectedData.Unprotect(encryptedBytes, null, DataProtectionScope.CurrentUser);
                var token = Encoding.UTF8.GetString(plainBytes);
                return string.IsNullOrWhiteSpace(token) ? null : token;
            }
            catch
            {
                ClearRefreshTokenInternal();
                return null;
            }
        }
    }

    public void Save(string username, string? refreshToken)
    {
        lock (_fileLock)
        {
            try
            {
                string? protectedToken = null;
                if (!string.IsNullOrWhiteSpace(refreshToken))
                {
                    var plainBytes = Encoding.UTF8.GetBytes(refreshToken);
                    var encryptedBytes = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);
                    protectedToken = Convert.ToBase64String(encryptedBytes);
                }

                WriteSession(new StoredSession
                {
                    LastUsername = username,
                    ProtectedRefreshToken = protectedToken
                });
            }
            catch
            {
            }
        }
    }

    public void ClearRefreshToken()
    {
        lock (_fileLock)
        {
            ClearRefreshTokenInternal();
        }
    }

    public void ClearAll()
    {
        lock (_fileLock)
        {
            try
            {
                if (File.Exists(_sessionFilePath)) File.Delete(_sessionFilePath);
            }
            catch
            {
            }
        }
    }

    public void DeleteLegacyCredentialsFile()
    {
        var legacyPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "last.json");
        try
        {
            if (File.Exists(legacyPath)) File.Delete(legacyPath);
        }
        catch
        {
        }
    }

    private void ClearRefreshTokenInternal()
    {
        var existing = Load();
        if (existing is null || existing.ProtectedRefreshToken is null) return;

        WriteSession(new StoredSession
        {
            LastUsername = existing.LastUsername,
            ProtectedRefreshToken = null
        });
    }

    private StoredSession? Load()
    {
        try
        {
            if (!File.Exists(_sessionFilePath)) return null;
            var json = File.ReadAllText(_sessionFilePath, Encoding.UTF8);
            return JsonSerializer.Deserialize<StoredSession>(json, jsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private void WriteSession(StoredSession session)
    {
        try
        {
            var directory = Path.GetDirectoryName(_sessionFilePath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            var json = JsonSerializer.Serialize(session, jsonOptions);
            var tempPath = $"{_sessionFilePath}.tmp";
            File.WriteAllText(tempPath, json, Encoding.UTF8);
            File.Move(tempPath, _sessionFilePath, overwrite: true);
        }
        catch
        {
        }
    }

    private sealed class StoredSession
    {
        public string? LastUsername { get; set; }
        public string? ProtectedRefreshToken { get; set; }
    }
}
