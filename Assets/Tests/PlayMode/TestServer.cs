using System;

/// <summary>
/// The server the upload tests also go through, for example the live one (https://dtwin.rqa.cz). With no server set
/// the tests only load the models locally. Each setting is taken from, in this order:
///   1. an environment variable (for command line runs): DT_TEST_SERVER_URL, DT_TEST_SERVER_USER, DT_TEST_SERVER_PASSWORD,
///      DT_TEST_SERVER_KEEP (1 keeps the test projects on the server)
///   2. Tools > Model Upload Tests > Server Round Trip (the password only until Unity is closed)
/// </summary>
public static class TestServer {

    public const string LiveUrl = "https://dtwin.rqa.cz";
    public const string LocalUrl = "http://127.0.0.1:5000";

    public const string UrlEnv = "DT_TEST_SERVER_URL";
    public const string UserEnv = "DT_TEST_SERVER_USER";
    public const string PasswordEnv = "DT_TEST_SERVER_PASSWORD";
    public const string KeepEnv = "DT_TEST_SERVER_KEEP";

    public const string UrlPrefsKey = "ModelUploadTests.ServerUrl";
    public const string UserPrefsKey = "ModelUploadTests.ServerUser";
    public const string PasswordSessionKey = "ModelUploadTests.ServerPassword";
    public const string KeepPrefsKey = "ModelUploadTests.ServerKeepProjects";

    /// <summary>No trailing slash. Empty when the tests run locally only.</summary>
    public static string Url => Get(UrlEnv, UrlPrefsKey, false).TrimEnd('/');
    public static string User => Get(UserEnv, UserPrefsKey, false);
    public static string Password => Get(PasswordEnv, PasswordSessionKey, true);

    public static bool KeepProjects {
        get {
            string env = Environment.GetEnvironmentVariable(KeepEnv);
            if (!string.IsNullOrWhiteSpace(env)) return env.Trim() == "1" || env.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
#if UNITY_EDITOR
            return UnityEditor.EditorPrefs.GetBool(KeepPrefsKey, false);
#else
            return false;
#endif
        }
    }

    public static bool Enabled => !string.IsNullOrEmpty(Url);
    public static bool HasCredentials => !string.IsNullOrEmpty(User) && !string.IsNullOrEmpty(Password);

    /// <summary>The server's host (and port), to name the run folder after it.</summary>
    public static string Host => Uri.TryCreate(Url, UriKind.Absolute, out Uri uri) ? uri.Authority.Replace(':', '-') : "server";

    static string Get(string envVar, string key, bool sessionOnly) {
        string env = Environment.GetEnvironmentVariable(envVar);
        if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
#if UNITY_EDITOR
        // The password is kept in SessionState (memory, until Unity is closed), not EditorPrefs (the registry, in plain text)
        string saved = sessionOnly ? UnityEditor.SessionState.GetString(key, "") : UnityEditor.EditorPrefs.GetString(key, "");
        return saved.Trim();
#else
        return "";
#endif
    }

    public static bool IsSetByEnvironment(string envVar) => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(envVar));
}
