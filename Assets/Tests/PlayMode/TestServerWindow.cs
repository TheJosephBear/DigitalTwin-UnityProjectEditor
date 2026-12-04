#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Model Upload Tests > Server Round Trip: picks the server (and its test account) the upload tests go through.
/// </summary>
public class TestServerWindow : EditorWindow {

    string _url;
    string _user;
    string _password;
    bool _keep;

    [MenuItem("Tools/Model Upload Tests/Server Round Trip...")]
    static void Open() {
        var window = GetWindow<TestServerWindow>(true, "Model Upload Tests – Server", true);
        window.minSize = new Vector2(460, 330);
    }

    void OnEnable() {
        _url = EditorPrefs.GetString(TestServer.UrlPrefsKey, "");
        _user = EditorPrefs.GetString(TestServer.UserPrefsKey, "");
        _password = SessionState.GetString(TestServer.PasswordSessionKey, "");
        _keep = EditorPrefs.GetBool(TestServer.KeepPrefsKey, false);
    }

    void OnGUI() {
        EditorGUILayout.HelpBox(
            "With a server set, every upload test also goes through it: the model is uploaded into a new project of the " +
            "test account, opened from there again (list, download, build, like opening a project) and the project is " +
            "deleted. Upload and download times are added to the report. Leave the URL empty to test locally only.",
            MessageType.Info);

        EditorGUILayout.Space();
        _url = EditorGUILayout.TextField("Server URL", _url);
        using (new EditorGUILayout.HorizontalScope()) {
            GUILayout.Space(EditorGUIUtility.labelWidth);
            if (GUILayout.Button("Live")) _url = TestServer.LiveUrl;
            if (GUILayout.Button("Local")) _url = TestServer.LocalUrl;
            if (GUILayout.Button("Off")) _url = "";
        }

        _user = EditorGUILayout.TextField("Test account", _user);
        _password = EditorGUILayout.PasswordField("Password", _password);
        _keep = EditorGUILayout.Toggle(new GUIContent("Keep the projects", "Don't delete the e2e_… projects, to look at them on the server"), _keep);

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "Use a test account: every model makes a project 'e2e_<model>_<time>' in it. The password is kept only until " +
            "Unity is closed. The environment variables " + TestServer.UrlEnv + ", " + TestServer.UserEnv + ", " +
            TestServer.PasswordEnv + " and " + TestServer.KeepEnv + " override these (for command line runs).",
            MessageType.None);

        string overridden = "";
        if (TestServer.IsSetByEnvironment(TestServer.UrlEnv)) overridden += " URL";
        if (TestServer.IsSetByEnvironment(TestServer.UserEnv)) overridden += " account";
        if (TestServer.IsSetByEnvironment(TestServer.PasswordEnv)) overridden += " password";
        if (TestServer.IsSetByEnvironment(TestServer.KeepEnv)) overridden += " keep";
        if (overridden.Length > 0) EditorGUILayout.HelpBox("Set by environment variables now:" + overridden, MessageType.Warning);

        GUILayout.FlexibleSpace();
        using (new EditorGUILayout.HorizontalScope()) {
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Cancel", GUILayout.Width(90))) Close();
            if (GUILayout.Button("Save", GUILayout.Width(90))) {
                EditorPrefs.SetString(TestServer.UrlPrefsKey, (_url ?? "").Trim());
                EditorPrefs.SetString(TestServer.UserPrefsKey, (_user ?? "").Trim());
                SessionState.SetString(TestServer.PasswordSessionKey, _password ?? "");
                EditorPrefs.SetBool(TestServer.KeepPrefsKey, _keep);
                Debug.Log(TestServer.Enabled
                    ? $"[ModelUploadTests] Upload tests go through {TestServer.Url} as {TestServer.User}"
                    : "[ModelUploadTests] Upload tests run locally only");
                Close();
            }
        }
    }
}
#endif
